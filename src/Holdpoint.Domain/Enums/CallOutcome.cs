namespace Holdpoint.Domain;

/// <summary>Cómo terminó una llamada (columna <c>tool_calls.outcome</c>). <c>InProgress</c> es el valor inicial; los demás salen de él y son finales. Siempre los escribe la gateway. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
public enum CallOutcome
{
    /// <summary>Valor inicial: la gateway recibió la llamada y está en curso (arrendamiento de 30 s).</summary>
    InProgress = 1,
    /// <summary>Se reenvió al servidor y el agente recibió la respuesta.</summary>
    Forwarded = 2,
    /// <summary>Política <c>Block</c> en el motor, o <c>Block</c> detectado al volver a comprobar antes de reenviar una aprobada.</summary>
    Blocked = 3,
    /// <summary>La llamada retenida pasó a <c>Rejected</c> y la gateway entregó el error al agente.</summary>
    Rejected = 4,
    /// <summary>La llamada retenida caducó (<c>Expired</c>).</summary>
    Expired = 5,
    /// <summary>El agente abandonó la espera o venció el arrendamiento de la llamada retenida.</summary>
    CancelledByAgent = 6,
    /// <summary>El reenvío no dio un resultado del servidor: respuesta HTTP que no es 2xx, fallo de conexión, plazo agotado o respuesta que no es un <c>CallToolResult</c> válido.</summary>
    ServerUnavailable = 7,
    /// <summary>El agente ya no esperaba y la llamada no le llegó: aprobada sin esperador, respondida tras el corte o con el arrendamiento vencido.</summary>
    NotDelivered = 8,
}
