namespace Holdpoint.Domain;

/// <summary>Veredicto del supervisor (columna <c>tool_calls.verdict</c>); <c>NULL</c> si la llamada no pasó por el supervisor. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
public enum Verdict
{
    /// <summary>La llamada encaja con la tarea declarada.</summary>
    Fits = 1,
    /// <summary>La llamada no encaja con la tarea declarada.</summary>
    DoesNotFit = 2,
    /// <summary>El supervisor no estuvo disponible.</summary>
    Unavailable = 3,
}
