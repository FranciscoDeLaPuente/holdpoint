using System.ComponentModel;

namespace Holdpoint.Domain;

/// <summary>Motivo del fallo de conexión con un servidor. Acompaña a <c>server_unreachable</c> y <c>not_an_mcp_server</c>. El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
[Description("Reason a connection to a server failed. Accompanies server_unreachable and not_an_mcp_server. The number is what travels and is stored (AD-9) and never changes meaning.")]
public enum ConnectionFailureReason
{
    /// <summary>No responde dentro del plazo (<c>HP_GATEWAY_CONNECT_TIMEOUT_SECONDS</c>, 10 s).</summary>
    Timeout = 1,
    /// <summary>El puerto rechaza la conexión.</summary>
    ConnectionRefused = 2,
    /// <summary>El nombre no resuelve.</summary>
    DnsFailure = 3,
    /// <summary>Falla el certificado o el TLS.</summary>
    TlsFailure = 4,
    /// <summary>Cualquier respuesta HTTP que no sea 2xx, salvo 401 y 403, que dan <c>server_credential_rejected</c>.</summary>
    HttpError = 5,
    /// <summary>Responde, pero no como servidor MCP: falla <c>server/discover</c> o <c>initialize</c>, el JSON-RPC no es válido o declara herramientas con datos que no se pueden guardar.</summary>
    Protocol = 6,
    /// <summary>Cualquier otro fallo no previsto; el detalle va en <c>detail</c> y en el log.</summary>
    Other = 7,
    /// <summary>Habla MCP, pero no hay ninguna versión del protocolo común con la gateway.</summary>
    UnsupportedVersion = 8,
}
