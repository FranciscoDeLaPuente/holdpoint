using System.ComponentModel;

namespace Holdpoint.Bff.Presentation;

/// <summary>Resultado de volver a leer las herramientas: lo que cambió y el servidor como queda.</summary>
/// <param name="Added">Nombres nuevos o que reaparecen.</param>
/// <param name="Retired">Nombres que el servidor ya no ofrece.</param>
/// <param name="Changed">Nombres que cambian de clasificación derivada.</param>
/// <param name="Server">El servidor después de la relectura.</param>
[Description("Outcome of reading the tools again: what changed and the server as it is now.")]
public sealed record RefreshResultDto(
    [property: Description("Names of new tools and of retired tools that are offered again.")] IReadOnlyList<string> Added,
    [property: Description("Names of tools the server no longer offers.")] IReadOnlyList<string> Retired,
    [property: Description("Names of tools whose derived classification changed.")] IReadOnlyList<string> Changed,
    [property: Description("The server after reading its tools.")] ServerDto Server);
