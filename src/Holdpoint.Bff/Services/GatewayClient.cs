using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Holdpoint.Bff.Presentation;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Services;

/// <summary>Resultado de pedir el alta a la gateway.</summary>
public abstract record GatewayRegisterResult
{
    /// <summary>La gateway guardó el servidor.</summary>
    /// <param name="Id">Identificador del servidor creado.</param>
    public sealed record Registered(Guid Id) : GatewayRegisterResult;

    /// <summary>La gateway rechazó el alta con un error conocido.</summary>
    /// <param name="Status">Estado HTTP (400, 409 o 422).</param>
    /// <param name="Code">Código de error.</param>
    /// <param name="Reason">Motivo del fallo de conexión, si lo trae.</param>
    public sealed record Rejected(int Status, ErrorCode Code, ConnectionFailureReason? Reason) : GatewayRegisterResult;

    /// <summary>No se llegó a la gateway o respondió algo inesperado; no se ha guardado nada.</summary>
    public sealed record Unavailable : GatewayRegisterResult;
}

/// <summary>Cliente de la gateway por la red interna (AD-10): <c>POST /internal/servers</c> con <c>X-Holdpoint-Service-Key</c>.</summary>
/// <param name="http">Cliente HTTP con la URL base y el plazo ya configurados.</param>
/// <param name="configuration">Configuración, de la que sale <c>HP_SERVICE_KEY</c>.</param>
/// <param name="logger">Registro; nunca recibe cuerpos ni la credencial.</param>
public sealed class GatewayClient(HttpClient http, IConfiguration configuration, ILogger<GatewayClient> logger)
{
    private const string ServiceKeyHeader = "X-Holdpoint-Service-Key";

    /// <summary>Pide a la gateway registrar un servidor.</summary>
    /// <param name="request">Datos del alta; la credencial solo viaja en el cuerpo hacia la gateway.</param>
    /// <param name="cancellationToken">Cancela la petición del cliente del bff.</param>
    /// <returns>El id creado, un error conocido de la gateway o «no disponible».</returns>
    public async Task<GatewayRegisterResult> RegisterAsync(RegisterServerRequest request, CancellationToken cancellationToken)
    {
        var serviceKey = configuration["HP_SERVICE_KEY"];
        if (http.BaseAddress is null || string.IsNullOrEmpty(serviceKey))
        {
            logger.LogError("HP_GATEWAY_INTERNAL_URL or HP_SERVICE_KEY is missing: the gateway cannot be called.");
            return new GatewayRegisterResult.Unavailable();
        }

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "internal/servers")
            {
                Content = JsonContent.Create(new { name = request.Name, url = request.Url, credential = request.Credential }),
            };
            message.Headers.Add(ServiceKeyHeader, serviceKey);
            using var response = await http.SendAsync(message, cancellationToken);
            return await TranslateAsync(response, cancellationToken);
        }
        catch (HttpRequestException e)
        {
            // Solo el tipo y el estado: el mensaje de la excepción no se registra.
            logger.LogError("Could not reach the gateway ({ErrorKind}, status {Status}).", e.HttpRequestError, e.StatusCode);
            return new GatewayRegisterResult.Unavailable();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError("The gateway did not respond within the timeout.");
            return new GatewayRegisterResult.Unavailable();
        }
    }

    private async Task<GatewayRegisterResult> TranslateAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var status = (int)response.StatusCode;
        try
        {
            if (response.StatusCode == HttpStatusCode.Created)
            {
                var created = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                if (created.TryGetProperty("id", out var id) && id.TryGetGuid(out var guid))
                {
                    return new GatewayRegisterResult.Registered(guid);
                }
            }
            else if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                return new GatewayRegisterResult.Rejected(status, ErrorCode.InvalidRequest, null);
            }
            else if (status is 409 or 422)
            {
                var problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                if (problem.TryGetProperty("code", out var codeValue) && codeValue.TryGetInt32(out var number)
                    && IsExpected(status, (ErrorCode)number))
                {
                    ConnectionFailureReason? reason = null;
                    if (problem.TryGetProperty("reason", out var reasonValue) && reasonValue.TryGetInt32(out var r)
                        && Enum.IsDefined((ConnectionFailureReason)r))
                    {
                        reason = (ConnectionFailureReason)r;
                    }
                    return new GatewayRegisterResult.Rejected(status, (ErrorCode)number, reason);
                }
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or NotSupportedException)
        {
            // Cuerpo ilegible: se trata como respuesta inesperada.
        }

        logger.LogError("Unexpected gateway response: status {Status}.", status);
        return new GatewayRegisterResult.Unavailable();
    }

    /// <summary>Solo se traducen los pares estado/código que la gateway documenta.</summary>
    private static bool IsExpected(int status, ErrorCode code) => (status, code) switch
    {
        (422, ErrorCode.ServerUnreachable or ErrorCode.NotAnMcpServer or ErrorCode.ServerCredentialRejected) => true,
        (409, ErrorCode.ServerNameTaken or ErrorCode.ToolConflict) => true,
        _ => false,
    };
}
