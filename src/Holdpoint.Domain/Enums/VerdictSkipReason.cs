namespace Holdpoint.Domain;

/// <summary>Por qué una llamada no pasó por el supervisor. Uso: <c>skipReason</c> en el <c>payload</c> de <c>VerdictIssued</c>. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
public enum VerdictSkipReason
{
    /// <summary>La herramienta es de solo lectura.</summary>
    ReadOnly = 1,
    /// <summary>La llamada está bloqueada por la política.</summary>
    Blocked = 2,
}
