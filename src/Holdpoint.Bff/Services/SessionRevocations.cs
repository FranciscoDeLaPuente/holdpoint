using System.Collections.Concurrent;

namespace Holdpoint.Bff.Services;

/// <summary>
/// Identificadores de las sesiones cerradas con logout, en memoria, hasta que su cookie caduque.
/// Tras un reinicio del bff la lista se pierde: es un límite aceptado.
/// </summary>
public sealed class SessionRevocations
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _revoked = new();

    public void Revoke(string sessionId, DateTimeOffset until)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var (id, expires) in _revoked)
        {
            if (expires <= now)
            {
                _revoked.TryRemove(id, out _);
            }
        }
        _revoked[sessionId] = until;
    }

    public bool IsRevoked(string sessionId) =>
        _revoked.TryGetValue(sessionId, out var until) && until > DateTimeOffset.UtcNow;
}
