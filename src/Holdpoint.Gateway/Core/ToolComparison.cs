using Holdpoint.Gateway.Adapters;

namespace Holdpoint.Gateway.Core;

/// <summary>Una herramienta guardada de un servidor, activa o retirada.</summary>
/// <param name="Id">Identificador de la herramienta.</param>
/// <param name="Name">Nombre exacto.</param>
/// <param name="DerivedClassification">Valor numérico de <c>Classification</c>.</param>
/// <param name="IsActive">Si no está retirada.</param>
public sealed record StoredTool(Guid Id, string Name, short DerivedClassification, bool IsActive);

/// <summary>Lo que cambia en una relectura, por nombre.</summary>
/// <param name="Added">Nuevas y reaparecidas.</param>
/// <param name="Retired">Activas que ya no se declaran.</param>
/// <param name="Changed">Activas que cambian de clasificación derivada.</param>
public sealed record ToolComparisonResult(
    IReadOnlyList<string> Added, IReadOnlyList<string> Retired, IReadOnlyList<string> Changed);

/// <summary>Comparación pura, por nombre exacto, de lo guardado con lo que declara el servidor.</summary>
public static class ToolComparison
{
    /// <summary>Compara las herramientas guardadas con las declaradas.</summary>
    /// <param name="stored">Herramientas guardadas, activas y retiradas.</param>
    /// <param name="declared">Herramientas que declara ahora el servidor.</param>
    /// <returns>Las nuevas, las retiradas y las cambiadas.</returns>
    public static ToolComparisonResult Compare(IReadOnlyList<StoredTool> stored, IReadOnlyList<NewTool> declared)
    {
        var byName = stored.ToDictionary(t => t.Name, StringComparer.Ordinal);
        var declaredNames = declared.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
        var added = declared
            .Where(t => !byName.TryGetValue(t.Name, out var known) || !known.IsActive)
            .Select(t => t.Name);
        var retired = stored
            .Where(t => t.IsActive && !declaredNames.Contains(t.Name))
            .Select(t => t.Name);
        var changed = declared
            .Where(t => byName.TryGetValue(t.Name, out var known)
                && known.IsActive && known.DerivedClassification != t.DerivedClassification)
            .Select(t => t.Name);
        return new ToolComparisonResult(Sorted(added), Sorted(retired), Sorted(changed));
    }

    private static List<string> Sorted(IEnumerable<string> names) => [.. names.Order(StringComparer.Ordinal)];
}
