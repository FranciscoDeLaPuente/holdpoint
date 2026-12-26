using System.ComponentModel;

namespace Holdpoint.Domain;

/// <summary>Clasificación de una herramienta. Columnas: <c>tools.derived_classification</c>, <c>tool_settings.classification_override</c>, <c>tool_calls.classification_applied</c>. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
[Description("Classification of a tool derived from its annotations. The number is what travels and is stored (AD-9) and never changes meaning.")]
public enum Classification
{
    /// <summary>Solo lectura (<c>readOnlyHint</c>).</summary>
    ReadOnly = 1,
    /// <summary>Herramienta con anotaciones que no es de solo lectura ni destructiva.</summary>
    Normal = 2,
    /// <summary>Destructiva (<c>destructiveHint</c>).</summary>
    Destructive = 3,
    /// <summary>Sin <c>readOnlyHint</c> ni <c>destructiveHint</c>.</summary>
    Unannotated = 4,
}
