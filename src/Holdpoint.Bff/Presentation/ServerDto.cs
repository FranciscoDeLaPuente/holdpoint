using System.ComponentModel;

namespace Holdpoint.Bff.Presentation;

/// <summary>Servidor registrado con sus herramientas activas. Nunca lleva la credencial, solo si la tiene.</summary>
/// <param name="Id">Identificador del servidor.</param>
/// <param name="Name">Nombre del servidor.</param>
/// <param name="Url">URL del endpoint MCP.</param>
/// <param name="HasCredential">Si el servidor se registró con credencial.</param>
/// <param name="ToolsReadAt">Última lectura de las herramientas.</param>
/// <param name="Tools">Herramientas activas.</param>
[Description("A registered server with its active tools. It never carries the credential, only whether it has one.")]
public sealed record ServerDto(
    [property: Description("Server id.")] Guid Id,
    [property: Description("Server name.")] string Name,
    [property: Description("URL of the MCP endpoint.")] string Url,
    [property: Description("Whether the server has a credential. The credential itself is never returned.")] bool HasCredential,
    [property: Description("Last time the tools were read.")] DateTimeOffset ToolsReadAt,
    [property: Description("Active tools only.")] IReadOnlyList<ToolDto> Tools);
