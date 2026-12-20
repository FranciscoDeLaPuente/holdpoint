namespace Holdpoint.Domain;

/// <summary>Enumerado CancellationCause (AD-9): el número es el que viaja y se guarda; nunca cambia de significado.</summary>
public enum CancellationCause
{
    AgentAborted = 1,
    LeaseExpired = 2,
}
