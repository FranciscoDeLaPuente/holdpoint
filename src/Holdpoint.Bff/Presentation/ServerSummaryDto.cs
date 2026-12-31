using System.ComponentModel;

namespace Holdpoint.Bff.Presentation;

/// <summary>Elemento de la lista de servidores.</summary>
/// <param name="Id">Identificador del servidor.</param>
/// <param name="Name">Nombre del servidor.</param>
/// <param name="Url">URL del endpoint MCP.</param>
/// <param name="ToolCount">Número de herramientas activas.</param>
/// <param name="ToolsReadAt">Última lectura de las herramientas.</param>
[Description("An item of the server list.")]
public sealed record ServerSummaryDto(
    [property: Description("Server id.")] Guid Id,
    [property: Description("Server name.")] string Name,
    [property: Description("URL of the MCP endpoint.")] string Url,
    [property: Description("Number of active tools.")] int ToolCount,
    [property: Description("Last time the tools were read.")] DateTimeOffset ToolsReadAt);
