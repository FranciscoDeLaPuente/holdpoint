namespace Holdpoint.Domain;

/// <summary>Por qué se canceló una llamada retenida. Uso: <c>cause</c> en el <c>payload</c> de <c>CallCancelledByAgent</c>. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
public enum CancellationCause
{
    /// <summary>El agente abandonó la espera.</summary>
    AgentAborted = 1,
    /// <summary>Venció el arrendamiento (<c>lease_until</c>) de la llamada retenida.</summary>
    LeaseExpired = 2,
}
