namespace Holdpoint.Domain;

/// <summary>Enumerado CallOutcome (AD-9): el número es el que viaja y se guarda; nunca cambia de significado.</summary>
public enum CallOutcome
{
    InProgress = 1,
    Forwarded = 2,
    Blocked = 3,
    Rejected = 4,
    Expired = 5,
    CancelledByAgent = 6,
    ServerUnavailable = 7,
    NotDelivered = 8,
}
