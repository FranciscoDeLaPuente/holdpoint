namespace Holdpoint.Domain;

/// <summary>Enumerado ConnectionFailureReason (AD-9): el número es el que viaja y se guarda; nunca cambia de significado.</summary>
public enum ConnectionFailureReason
{
    Timeout = 1,
    ConnectionRefused = 2,
    DnsFailure = 3,
    TlsFailure = 4,
    HttpError = 5,
    Protocol = 6,
    Other = 7,
}
