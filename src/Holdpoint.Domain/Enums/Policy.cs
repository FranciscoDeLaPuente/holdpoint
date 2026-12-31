using System.ComponentModel;

namespace Holdpoint.Domain;

/// <summary>Política de una herramienta. Columnas: <c>tool_settings.policy_override</c>, <c>tool_calls.policy_applied</c>. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
[Description("Policy of a tool. The number is what travels and is stored (AD-9) and never changes meaning.")]
public enum Policy
{
    /// <summary>Permitir la llamada.</summary>
    Allow = 1,
    /// <summary>Bloquear la llamada: el agente recibe <c>blocked_by_policy</c>.</summary>
    Block = 2,
    /// <summary>Retener la llamada hasta que un responsable la apruebe o la rechace.</summary>
    RequireApproval = 3,
}
