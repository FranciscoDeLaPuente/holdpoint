using System.ComponentModel;

namespace Holdpoint.Domain;

/// <summary>Origen de la política aplicada. Columna: <c>tool_calls.policy_source</c>. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
[Description("Origin of the applied policy. The number is what travels and is stored (AD-9) and never changes meaning.")]
public enum PolicySource
{
    /// <summary>Propuesta, calculada y no guardada (sin política manual).</summary>
    Proposed = 1,
    /// <summary>Política manual (<c>policy_override</c> con valor).</summary>
    Manual = 2,
}
