namespace Holdpoint.Domain;

/// <summary>Tipo de sesión (columna <c>sessions.kind</c>). El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
public enum SessionKind
{
    /// <summary>La crea <c>declare_goal</c>.</summary>
    Declared = 1,
    /// <summary>La sesión sin objetivo del agente.</summary>
    Implicit = 2,
}
