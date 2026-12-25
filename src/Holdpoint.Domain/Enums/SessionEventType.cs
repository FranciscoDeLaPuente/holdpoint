namespace Holdpoint.Domain;

/// <summary>Tipo de evento del registro (columna <c>session_events.type</c>); el <c>payload</c> de cada uno depende del tipo. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
public enum SessionEventType
{
    /// <summary>Objetivo declarado (<c>payload</c>: <c>{ goal, previousGoal }</c>).</summary>
    GoalDeclared = 1,
    /// <summary>Llamada recibida (<c>{ tool, server, arguments, goal }</c>, con los argumentos ocultos).</summary>
    CallReceived = 2,
    /// <summary>Política aplicada (<c>{ classification, policy, policySource, sessionGrantApplied }</c>).</summary>
    PolicyApplied = 3,
    /// <summary>Veredicto emitido (<c>{ verdict, explanation }</c>, o <c>{ verdict: null, skipReason }</c>).</summary>
    VerdictIssued = 4,
    /// <summary>Llamada retenida (<c>{ expiresAt }</c>).</summary>
    CallHeld = 5,
    /// <summary>Llamada aprobada por un responsable (<c>{ sessionGrant }</c>).</summary>
    CallApproved = 6,
    /// <summary>Llamada rechazada por un responsable (<c>{ reason }</c>).</summary>
    CallRejected = 7,
    /// <summary>Llamada retenida caducada (<c>{}</c>).</summary>
    CallExpired = 8,
    /// <summary>Llamada cancelada por el agente (<c>{ cause }</c>, con <c>CancellationCause</c>).</summary>
    CallCancelledByAgent = 9,
    /// <summary>Aprobada o en curso, pero ya nadie la esperaba (<c>{}</c>).</summary>
    CallAbandoned = 10,
    /// <summary>Respuesta de la herramienta (<c>{ isError, content }</c>, con <c>isError</c> normalizado).</summary>
    ToolResponded = 11,
    /// <summary>Error devuelto al agente (<c>{ code, message }</c>, con <c>code</c> de <c>ErrorCode</c>).</summary>
    ErrorReturned = 12,
}
