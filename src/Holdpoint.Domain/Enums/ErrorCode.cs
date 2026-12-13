namespace Holdpoint.Domain;

/// <summary>Enumerado ErrorCode (AD-9): el número es el que viaja y se guarda; nunca cambia de significado.</summary>
public enum ErrorCode
{
    InvalidCredentials = 1,
    ServerUnreachable = 2,
    NotAnMcpServer = 3,
    ServerNameTaken = 4,
    ToolConflict = 5,
    ServerNotFound = 6,
    ToolNotFound = 7,
    CallNotFound = 8,
    SessionNotFound = 9,
    MaxWaitOutOfRange = 10,
    AlreadyResolved = 11,
    Forbidden = 12,
    Unauthenticated = 13,
    BlockedByPolicy = 14,
    Rejected = 15,
    RejectedNoReason = 16,
    Expired = 17,
    ServerUnavailable = 18,
    InvalidRequest = 19,
    GatewayUnavailable = 20,
    ServerHttpError = 21,
    ServerCredentialRejected = 22,
}
