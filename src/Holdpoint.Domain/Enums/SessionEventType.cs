namespace Holdpoint.Domain;

/// <summary>Enumerado SessionEventType (AD-9): el número es el que viaja y se guarda; nunca cambia de significado.</summary>
public enum SessionEventType
{
    GoalDeclared = 1,
    CallReceived = 2,
    PolicyApplied = 3,
    VerdictIssued = 4,
    CallHeld = 5,
    CallApproved = 6,
    CallRejected = 7,
    CallExpired = 8,
    CallCancelledByAgent = 9,
    CallAbandoned = 10,
    ToolResponded = 11,
    ErrorReturned = 12,
}
