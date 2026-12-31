using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.Json;
using Holdpoint.Domain;
using Holdpoint.Gateway.Core;
using ModelContextProtocol;
using ModelContextProtocol.Client;

namespace Holdpoint.Gateway.Adapters;

/// <summary>Sonda MCP: conecta (con Bearer si hay credencial), negocia la versión (<c>server/discover</c> o <c>initialize</c>), lee <c>tools/list</c> y traduce los fallos a <c>reason</c>.</summary>
/// <param name="logger">Registro de los fallos que no se saben clasificar.</param>
public sealed class McpProbe(ILogger<McpProbe> logger) : IMcpProbe
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<DiscoveredTool>> ListToolsAsync(
        Uri url, string? credential, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // El plazo es único para la conexión, initialize, tools/list y el cierre de la sesión.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            // Sin fijar la versión: el cliente negocia (server/discover y, si no lo entiende, initialize).
            return await ReadToolsAsync(url, credential, deadline.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.Timeout, "Timed out");
        }
        catch (Exception e) when (e is not ProbeException and not OperationCanceledException)
        {
            // Una cancelación por el plazo propio puede llegar envuelta en otra excepción.
            if (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.Timeout, "Timed out", e);
            }
            throw Translate(e);
        }
    }

    /// <summary>Abre la sesión MCP, con el Bearer si hay credencial, lee las herramientas y la cierra.</summary>
    private static async Task<IReadOnlyList<DiscoveredTool>> ReadToolsAsync(
        Uri url, string? credential, CancellationToken cancellationToken)
    {
        using var http = new HttpClient(new DeadlineHandler(cancellationToken));
        var options = new HttpClientTransportOptions
        {
            Endpoint = url,
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = credential is null ? null : new Dictionary<string, string> { ["Authorization"] = "Bearer " + credential },
        };
        await using var transport = new HttpClientTransport(options, http);
        await using var client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
        try
        {
            var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);
            return [.. tools.Select(t => ToDiscovered(t.ProtocolTool))];
        }
        // Ya conectado, el SDK no valida la lista: una mal formada (nombre o esquema nulos, un elemento null) sale
        // como una de estas excepciones. El servidor ha respondido, así que es un fallo de protocolo.
        catch (Exception e) when (e is ArgumentException or NullReferenceException)
        {
            throw new ProbeException(ErrorCode.NotAnMcpServer, ConnectionFailureReason.Protocol, "The server declares a malformed tool list", e);
        }
    }

    /// <summary>
    /// Aplica el plazo de la sonda a todas las peticiones. Hace falta por el <c>DELETE</c> con el que el SDK cierra la
    /// sesión: no recibe ningún token y, sin respuesta, esperaría los 100 s de <see cref="HttpClient"/>.
    /// </summary>
    /// <param name="deadline">Token del plazo, enlazado con la cancelación de quien llama.</param>
    private sealed class DeadlineHandler(CancellationToken deadline) : DelegatingHandler(new HttpClientHandler())
    {
        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline);
            return await base.SendAsync(request, linked.Token);
        }
    }

    /// <summary>Convierte la herramienta del protocolo en la del dominio de la gateway.</summary>
    private static DiscoveredTool ToDiscovered(ModelContextProtocol.Protocol.Tool tool) => new(
        tool.Name,
        tool.Description,
        tool.InputSchema.GetRawText(),
        tool.Annotations is null ? null : JsonSerializer.Serialize(tool.Annotations),
        tool.Annotations?.ReadOnlyHint,
        tool.Annotations?.DestructiveHint);

    /// <summary>Busca en la cadena de excepciones la que indica que el servidor habla MCP sin una versión común.</summary>
    /// <param name="e">Excepción lanzada por el cliente MCP.</param>
    /// <returns>La excepción que lo indica, o <see langword="null"/> si el fallo es de otra clase.</returns>
    private static Exception? FindUnsupportedVersion(Exception e)
    {
        for (var inner = e; inner is not null; inner = inner.InnerException)
        {
            if (inner is UnsupportedProtocolVersionException
                || inner is McpProtocolException { ErrorCode: McpErrorCode.UnsupportedProtocolVersion }
                // El SDK 2.4.0 no tiene un tipo propio para la versión no soportada en la respuesta de initialize:
                // solo se reconoce por el mensaje de su excepción local. Los errores remotos (McpProtocolException)
                // traen un texto del servidor y no se pueden reconocer así.
                || (inner is McpException and not McpProtocolException
                    && inner.Message.StartsWith("Server protocol version mismatch", StringComparison.Ordinal)))
            {
                return inner;
            }
        }
        return null;
    }

    /// <summary>Traduce un fallo del cliente MCP al código de error y al motivo de la API.</summary>
    private ProbeException Translate(Exception e)
    {
        for (var inner = e; inner is not null; inner = inner.InnerException)
        {
            if (inner is HttpRequestException { StatusCode: { } status })
            {
                return status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? new ProbeException(ErrorCode.ServerCredentialRejected, null, "Credential rejected", e)
                    : new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.HttpError, "Invalid HTTP response", e);
            }
            if (inner is AuthenticationException)
            {
                return new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.TlsFailure, "TLS failure", e);
            }
            if (inner is SocketException socket)
            {
                var reason = socket.SocketErrorCode switch
                {
                    SocketError.HostNotFound or SocketError.TryAgain or SocketError.NoData => ConnectionFailureReason.DnsFailure,
                    SocketError.ConnectionRefused => ConnectionFailureReason.ConnectionRefused,
                    _ => ConnectionFailureReason.Other,
                };
                return new ProbeException(ErrorCode.ServerUnreachable, reason, "Could not connect", e);
            }
        }
        if (FindUnsupportedVersion(e) is { } unsupported)
        {
            // El mensaje del SDK trae las versiones («Expected …, got …») y no contiene datos sensibles.
            return new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.UnsupportedVersion,
                "No common MCP version: " + unsupported.Message, e);
        }
        if (e is McpException or JsonException or InvalidOperationException or NotSupportedException)
        {
            return new ProbeException(ErrorCode.NotAnMcpServer, ConnectionFailureReason.Protocol, "The server does not speak MCP", e);
        }
        logger.LogWarning(e, "Unclassified failure connecting to the MCP server");
        return new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.Other, "Connection failed", e);
    }
}
