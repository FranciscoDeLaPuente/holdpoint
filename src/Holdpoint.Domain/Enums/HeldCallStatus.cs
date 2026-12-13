namespace Holdpoint.Domain;

/// <summary>Enumerado HeldCallStatus (AD-9): el número es el que viaja y se guarda; nunca cambia de significado.</summary>
public enum HeldCallStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Expired = 4,
    CancelledByAgent = 5,
}
