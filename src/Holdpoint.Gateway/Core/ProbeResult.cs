using Holdpoint.Domain;

namespace Holdpoint.Gateway.Core;

/// <summary>Herramienta que declara un servidor MCP en <c>tools/list</c>.</summary>
/// <param name="Name">Nombre exacto de la herramienta.</param>
/// <param name="Description">Descripción, si la hay.</param>
/// <param name="InputSchemaJson">Esquema de entrada, en JSON.</param>
/// <param name="AnnotationsJson">Anotaciones, en JSON, o <see langword="null"/> si no tiene.</param>
/// <param name="ReadOnlyHint">Anotación <c>readOnlyHint</c>, si se declara.</param>
/// <param name="DestructiveHint">Anotación <c>destructiveHint</c>, si se declara.</param>
public sealed record DiscoveredTool(
    string Name, string? Description, string InputSchemaJson, string? AnnotationsJson, bool? ReadOnlyHint, bool? DestructiveHint);

/// <summary>Fallo al conectar con el servidor MCP: el código de error y, salvo en el rechazo de la credencial, el motivo.</summary>
/// <param name="code">Código de error de la API.</param>
/// <param name="reason">Motivo del fallo de conexión, o <see langword="null"/> si el código no lo lleva.</param>
/// <param name="message">Detalle para el diagnóstico; no debe contener credenciales.</param>
/// <param name="inner">Excepción original.</param>
public sealed class ProbeException(ErrorCode code, ConnectionFailureReason? reason, string message, Exception? inner = null)
    : Exception(message, inner)
{
    /// <summary>Código de error de la API.</summary>
    public ErrorCode Code { get; } = code;
    /// <summary>Motivo del fallo de conexión, si el código lo lleva.</summary>
    public ConnectionFailureReason? Reason { get; } = reason;
}

/// <summary>Conecta con un servidor MCP y lee sus herramientas.</summary>
public interface IMcpProbe
{
    /// <summary>Conecta con el servidor y devuelve sus herramientas.</summary>
    /// <param name="url">URL del servidor MCP.</param>
    /// <param name="credential">Credencial que se envía como Bearer; con <see langword="null"/> no se envía <c>Authorization</c>.</param>
    /// <param name="timeout">Plazo total de la conexión, la negociación y <c>tools/list</c>.</param>
    /// <param name="cancellationToken">Token de cancelación del llamador.</param>
    /// <returns>Las herramientas que declara el servidor.</returns>
    /// <exception cref="ProbeException">No se pudo conectar o el servidor no habla MCP.</exception>
    Task<IReadOnlyList<DiscoveredTool>> ListToolsAsync(Uri url, string? credential, TimeSpan timeout, CancellationToken cancellationToken);
}
