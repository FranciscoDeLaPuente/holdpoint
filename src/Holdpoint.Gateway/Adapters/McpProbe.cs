using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.Json;
using Holdpoint.Domain;
using Holdpoint.Gateway.Core;
using ModelContextProtocol;
using ModelContextProtocol.Client;

namespace Holdpoint.Gateway.Adapters;

/// <summary>Sonda MCP: conecta con Bearer, hace <c>initialize</c> y <c>tools/list</c> y traduce los fallos a <c>reason</c>.</summary>
public sealed class McpProbe(ILogger<McpProbe> logger) : IMcpProbe
{
    public async Task<IReadOnlyList<DiscoveredTool>> ListToolsAsync(
        Uri url, string credential, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // El plazo es único para la conexión, initialize y tools/list.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            await using var transport = new HttpClientTransport(new HttpClientTransportOptions
            {
                Endpoint = url,
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + credential },
            });
            // Se fija 2025-11-25 para usar el apretón de manos initialize (AC-8): sin ello el cliente prueba antes server/discover.
            var options = new McpClientOptions { ProtocolVersion = "2025-11-25" };
            await using var client = await McpClient.CreateAsync(transport, options, cancellationToken: deadline.Token);
            var tools = await client.ListToolsAsync(cancellationToken: deadline.Token);
            return [.. tools.Select(t => ToDiscovered(t.ProtocolTool))];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.Timeout, "Plazo agotado");
        }
        catch (Exception e) when (e is not ProbeException and not OperationCanceledException)
        {
            // Una cancelación por el plazo propio puede llegar envuelta en otra excepción.
            if (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.Timeout, "Plazo agotado", e);
            }
            throw Translate(e);
        }
    }

    private static DiscoveredTool ToDiscovered(ModelContextProtocol.Protocol.Tool tool) => new(
        tool.Name,
        tool.Description,
        tool.InputSchema.GetRawText(),
        tool.Annotations is null ? null : JsonSerializer.Serialize(tool.Annotations),
        tool.Annotations?.ReadOnlyHint,
        tool.Annotations?.DestructiveHint);

    private ProbeException Translate(Exception e)
    {
        for (var inner = e; inner is not null; inner = inner.InnerException)
        {
            if (inner is HttpRequestException { StatusCode: { } status })
            {
                return status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? new ProbeException(ErrorCode.ServerCredentialRejected, null, "Credencial rechazada", e)
                    : new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.HttpError, "Respuesta HTTP no válida", e);
            }
            if (inner is AuthenticationException)
            {
                return new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.TlsFailure, "Fallo de TLS", e);
            }
            if (inner is SocketException socket)
            {
                var reason = socket.SocketErrorCode switch
                {
                    SocketError.HostNotFound or SocketError.TryAgain or SocketError.NoData => ConnectionFailureReason.DnsFailure,
                    SocketError.ConnectionRefused => ConnectionFailureReason.ConnectionRefused,
                    _ => ConnectionFailureReason.Other,
                };
                return new ProbeException(ErrorCode.ServerUnreachable, reason, "No se pudo conectar", e);
            }
        }
        if (e is McpException or JsonException or InvalidOperationException or NotSupportedException)
        {
            return new ProbeException(ErrorCode.NotAnMcpServer, ConnectionFailureReason.Protocol, "El servidor no habla MCP", e);
        }
        logger.LogWarning(e, "Fallo no clasificado al conectar con el servidor MCP");
        return new ProbeException(ErrorCode.ServerUnreachable, ConnectionFailureReason.Other, "Fallo al conectar", e);
    }
}
