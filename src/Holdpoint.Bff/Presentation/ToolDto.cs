using System.ComponentModel;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Presentation;

/// <summary>Una herramienta activa de un servidor con su clasificación y su política efectiva.</summary>
/// <param name="Id">Identificador de la herramienta.</param>
/// <param name="Name">Nombre de la herramienta en MCP, exacto.</param>
/// <param name="Description">Descripción que declara el servidor, si la hay.</param>
/// <param name="Classification">Clasificación efectiva.</param>
/// <param name="ClassificationSource">Origen de la clasificación.</param>
/// <param name="Policy">Política efectiva.</param>
/// <param name="PolicySource">Origen de la política.</param>
[Description("An active tool of a server with its classification and effective policy.")]
public sealed record ToolDto(
    [property: Description("Tool id.")] Guid Id,
    [property: Description("Exact MCP tool name.")] string Name,
    [property: Description("Description declared by the server, if any.")] string? Description,
    [property: Description("Effective classification.")] Classification Classification,
    [property: Description("Origin of the classification.")] ClassificationSource ClassificationSource,
    [property: Description("Effective policy.")] Policy Policy,
    [property: Description("Origin of the policy.")] PolicySource PolicySource);
