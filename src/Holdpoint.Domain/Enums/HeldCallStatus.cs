namespace Holdpoint.Domain;

/// <summary>Estado de una llamada retenida (columna <c>held_calls.status</c>). Solo cambia de <c>Pending</c> a un estado final. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
public enum HeldCallStatus
{
    /// <summary>A la espera de decisión (valor inicial).</summary>
    Pending = 1,
    /// <summary>Aprobada por un responsable.</summary>
    Approved = 2,
    /// <summary>Rechazada por un responsable.</summary>
    Rejected = 3,
    /// <summary>Caducó el plazo de espera sin decisión.</summary>
    Expired = 4,
    /// <summary>El agente abandonó la espera o venció el arrendamiento.</summary>
    CancelledByAgent = 5,
}
