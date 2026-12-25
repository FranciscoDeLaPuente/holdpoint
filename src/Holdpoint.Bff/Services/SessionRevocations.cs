using System.Collections.Concurrent;

namespace Holdpoint.Bff.Services;

/// <summary>
/// Identificadores de las sesiones cerradas con logout, en memoria, hasta que su cookie caduque.
/// Tras un reinicio del bff la lista se pierde: es un límite aceptado.
/// </summary>
public sealed class SessionRevocations
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _revoked = new();

    /// <summary>Marca la sesión como cerrada hasta el instante indicado y limpia las entradas ya caducadas.</summary>
    /// <param name="sessionId">Identificador de la sesión (claim <c>session_id</c>).</param>
    /// <param name="until">Cuándo caduca la cookie; pasado ese instante ya no hace falta recordarla.</param>
    public void Revoke(string sessionId, DateTimeOffset until)
    {
        // Se purgan aquí las caducadas para que el diccionario no crezca sin límite, sin un temporizador aparte.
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

    /// <summary>Indica si la sesión se cerró con logout y su cookie aún no ha caducado.</summary>
    /// <param name="sessionId">Identificador de la sesión (claim <c>session_id</c>).</param>
    /// <returns><c>true</c> si la sesión está revocada.</returns>
    public bool IsRevoked(string sessionId) =>
        _revoked.TryGetValue(sessionId, out var until) && until > DateTimeOffset.UtcNow;
}
