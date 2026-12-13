namespace Holdpoint.Domain;

/// <summary>Enumerado Policy (AD-9): el número es el que viaja y se guarda; nunca cambia de significado.</summary>
public enum Policy
{
    Allow = 1,
    Block = 2,
    RequireApproval = 3,
}
