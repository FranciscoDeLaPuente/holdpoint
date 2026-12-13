namespace Holdpoint.Domain;

/// <summary>Enumerado VerdictSkipReason (AD-9): el número es el que viaja y se guarda; nunca cambia de significado.</summary>
public enum VerdictSkipReason
{
    ReadOnly = 1,
    Blocked = 2,
}
