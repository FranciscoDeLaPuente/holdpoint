using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Holdpoint.Bff.Presentation;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Services;

/// <summary>Resultado de pedir a la gateway un alta o una relectura.</summary>
public abstract record GatewayResult
{
    /// <summary>La gateway guardó el servidor.</summary>
    /// <param name="Id">Identificador del servidor creado.</param>
    public sealed record Registered(Guid Id) : GatewayResult;

    /// <summary>La gateway volvió a leer las herramientas y guardó los cambios.</summary>
    /// <param name="Added">Nuevas y reaparecidas.</param>
    /// <param name="Retired">Las que el servidor ya no ofrece.</param>
    /// <param name="Changed">Las que cambian de clasificación derivada.</param>
    public sealed record Refreshed(
        IReadOnlyList<string> Added, IReadOnlyList<string> Retired, IReadOnlyList<string> Changed) : GatewayResult;

    /// <summary>La gateway rechazó la petición con un error conocido.</summary>
    /// <param name="Status">Estado HTTP (400, 404, 409 o 422).</param>
    /// <param name="Code">Código de error.</param>
    /// <param name="Reason">Motivo del fallo de conexión, si lo trae.</param>
    public sealed record Rejected(int Status, ErrorCode Code, ConnectionFailureReason? Reason) : GatewayResult;

    /// <summary>No se llegó a la gateway o respondió algo inesperado; no consta que se haya guardado nada.</summary>
    public sealed record Unavailable : GatewayResult;
}

/// <summary>Cliente de la gateway por la red interna (AD-10): <c>/internal/servers</c> con <c>X-Holdpoint-Service-Key</c>.</summary>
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
    public Task<GatewayResult> RegisterAsync(RegisterServerRequest request, CancellationToken cancellationToken) =>
        SendAsync(
            "internal/servers",
            JsonContent.Create(new { name = request.Name, url = request.Url, credential = request.Credential }),
            HttpStatusCode.Created, ReadRegistered, cancellationToken);

    /// <summary>Pide a la gateway volver a leer las herramientas de un servidor.</summary>
    /// <param name="id">Identificador del servidor.</param>
    /// <param name="cancellationToken">Cancela la petición del cliente del bff.</param>
    /// <returns>Lo que cambió, un error conocido de la gateway o «no disponible».</returns>
    public Task<GatewayResult> RefreshAsync(Guid id, CancellationToken cancellationToken) =>
        SendAsync($"internal/servers/{id}/refresh", null, HttpStatusCode.OK, ReadRefreshed, cancellationToken);

    /// <summary>Envía un POST a la gateway y traduce la respuesta; el plazo es el del cliente HTTP.</summary>
    private async Task<GatewayResult> SendAsync(
        string path, HttpContent? content, HttpStatusCode success, Func<JsonElement, GatewayResult?> readSuccess,
        CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        var serviceKey = configuration["HP_SERVICE_KEY"];
        if (http.BaseAddress is null || string.IsNullOrEmpty(serviceKey))
        {
            logger.LogError("HP_GATEWAY_INTERNAL_URL or HP_SERVICE_KEY is missing: the gateway cannot be called.");
            return new GatewayResult.Unavailable();
        }

        try
        {
            message.Headers.Add(ServiceKeyHeader, serviceKey);
            using var response = await http.SendAsync(message, cancellationToken);
            return await TranslateAsync(response, success, readSuccess, cancellationToken);
        }
        catch (HttpRequestException e)
        {
            // Solo el tipo y el estado: el mensaje de la excepción no se registra.
            logger.LogError("Could not reach the gateway ({ErrorKind}, status {Status}).", e.HttpRequestError, e.StatusCode);
            return new GatewayResult.Unavailable();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError("The gateway did not respond within the timeout.");
            return new GatewayResult.Unavailable();
        }
    }

    private async Task<GatewayResult> TranslateAsync(
        HttpResponseMessage response, HttpStatusCode success, Func<JsonElement, GatewayResult?> readSuccess,
        CancellationToken cancellationToken)
    {
        var status = (int)response.StatusCode;
        try
        {
            if (response.StatusCode == success)
            {
                var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                if (readSuccess(body) is { } result)
                {
                    return result;
                }
            }
            else if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                return new GatewayResult.Rejected(status, ErrorCode.InvalidRequest, null);
            }
            else if (status is 404 or 409 or 422)
            {
                var problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                if (problem.TryGetProperty("code", out var codeValue) && codeValue.TryGetInt32(out var number)
                    && IsExpected(success, status, (ErrorCode)number))
                {
                    ConnectionFailureReason? reason = null;
                    if (problem.TryGetProperty("reason", out var reasonValue) && reasonValue.TryGetInt32(out var r)
                        && Enum.IsDefined((ConnectionFailureReason)r))
                    {
                        reason = (ConnectionFailureReason)r;
                    }
                    return new GatewayResult.Rejected(status, (ErrorCode)number, reason);
                }
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or NotSupportedException)
        {
            // Cuerpo ilegible: se trata como respuesta inesperada.
        }

        logger.LogError("Unexpected gateway response: status {Status}.", status);
        return new GatewayResult.Unavailable();
    }

    private static GatewayResult? ReadRegistered(JsonElement body) =>
        body.TryGetProperty("id", out var id) && id.TryGetGuid(out var guid) ? new GatewayResult.Registered(guid) : null;

    private static GatewayResult? ReadRefreshed(JsonElement body) =>
        ReadNames(body, "added") is { } added && ReadNames(body, "retired") is { } retired
        && ReadNames(body, "changed") is { } changed
            ? new GatewayResult.Refreshed(added, retired, changed)
            : null;

    private static List<string>? ReadNames(JsonElement body, string property) =>
        body.TryGetProperty(property, out var list) && list.ValueKind == JsonValueKind.Array
        && list.EnumerateArray().All(name => name.ValueKind == JsonValueKind.String)
            ? [.. list.EnumerateArray().Select(name => name.GetString()!)]
            : null;

    /// <summary>Solo se traducen los pares estado/código que la gateway documenta.</summary>
    private static bool IsExpected(HttpStatusCode success, int status, ErrorCode code) => (status, code) switch
    {
        (422, ErrorCode.ServerUnreachable or ErrorCode.NotAnMcpServer or ErrorCode.ServerCredentialRejected) => true,
        (409, ErrorCode.ServerNameTaken or ErrorCode.ToolConflict) => true,
        // El alta (201) no tiene un servidor que no encontrar: solo la relectura.
        (404, ErrorCode.ServerNotFound) => success == HttpStatusCode.OK,
        _ => false,
    };
}
