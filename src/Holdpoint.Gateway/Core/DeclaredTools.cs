using Holdpoint.Domain;
using Holdpoint.Gateway.Adapters;

namespace Holdpoint.Gateway.Core;

/// <summary>Lo que comparten el alta y la relectura sobre la lista que declara un servidor.</summary>
internal static class DeclaredTools
{
    /// <summary>Comprueba los nombres de la lista y la clasifica.</summary>
    /// <param name="discovered">Herramientas leídas del servidor.</param>
    /// <returns>
    /// Las herramientas listas para guardar, o <see langword="null"/> si alguna usa el nombre reservado o se repite.
    /// </returns>
    public static IReadOnlyList<NewTool>? Classify(IReadOnlyList<DiscoveredTool> discovered)
    {
        // Se comprueba aquí, antes de guardar, el conflicto dentro del propio servidor; el índice único cubre el resto.
        var names = discovered.Select(t => t.Name).ToList();
        if (names.Contains(ToolClassifier.DeclareGoalToolName) || names.Distinct(StringComparer.Ordinal).Count() != names.Count)
        {
            return null;
        }
        return [.. discovered.Select(t => new NewTool(
            t.Name, t.Description, t.InputSchemaJson, t.AnnotationsJson,
            (short)ToolClassifier.Classify(t.ReadOnlyHint, t.DestructiveHint)))];
    }
}
