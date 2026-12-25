using Holdpoint.Domain;

namespace Holdpoint.Gateway.Core;

/// <summary>Herramienta que declara un servidor MCP en <c>tools/list</c>.</summary>
public sealed record DiscoveredTool(
    string Name, string? Description, string InputSchemaJson, string? AnnotationsJson, bool? ReadOnlyHint, bool? DestructiveHint);

/// <summary>Fallo al conectar con el servidor MCP: el código de error y, salvo en el rechazo de la credencial, el motivo.</summary>
public sealed class ProbeException(ErrorCode code, ConnectionFailureReason? reason, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public ErrorCode Code { get; } = code;
    public ConnectionFailureReason? Reason { get; } = reason;
}

/// <summary>Conecta con un servidor MCP y lee sus herramientas.</summary>
public interface IMcpProbe
{
    Task<IReadOnlyList<DiscoveredTool>> ListToolsAsync(Uri url, string credential, TimeSpan timeout, CancellationToken cancellationToken);
}
