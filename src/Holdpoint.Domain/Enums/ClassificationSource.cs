using System.ComponentModel;

namespace Holdpoint.Domain;

/// <summary>Origen de la clasificación. Uso: <c>Tool.classificationSource</c> en la API. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
[Description("Origin of the classification. The number is what travels and is stored (AD-9) and never changes meaning.")]
public enum ClassificationSource
{
    /// <summary>Calculada por <c>Domain</c> a partir de las anotaciones de la herramienta.</summary>
    Derived = 1,
    /// <summary>Corregida a mano (<c>classification_override</c>).</summary>
    Manual = 2,
}
