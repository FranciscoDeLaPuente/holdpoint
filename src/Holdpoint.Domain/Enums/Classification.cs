namespace Holdpoint.Domain;

/// <summary>Enumerado Classification (AD-9): el número es el que viaja y se guarda; nunca cambia de significado.</summary>
public enum Classification
{
    ReadOnly = 1,
    Normal = 2,
    Destructive = 3,
    Unannotated = 4,
}
