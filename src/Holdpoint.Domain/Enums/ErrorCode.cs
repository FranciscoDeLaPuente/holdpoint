using System.ComponentModel;

namespace Holdpoint.Domain;

/// <summary>Código de error estable (<c>code</c>) con su texto declarado (<c>codeDesc</c>). Del 1 al 13, el 19, el 20 y el 22, los de la API REST; del 14 al 18 y el 21, los que recibe el agente por MCP (FR-12). El número es el que viaja y se guarda (AD-9) y nunca cambia de significado.</summary>
[Description("Stable error code (code) with its declared text (codeDesc). The number is what travels and is stored (AD-9) and never changes meaning.")]
public enum ErrorCode
{
    /// <summary><c>invalid_credentials</c> (401): usuario o contraseña incorrectos.</summary>
    InvalidCredentials = 1,
    /// <summary><c>server_unreachable</c> (422): la gateway no pudo conectar con el servidor; con <c>reason</c>.</summary>
    ServerUnreachable = 2,
    /// <summary><c>not_an_mcp_server</c> (422): el servidor responde, pero no como servidor MCP; con <c>reason</c>.</summary>
    NotAnMcpServer = 3,
    /// <summary><c>server_name_taken</c> (409): ya hay un servidor con ese nombre (sin distinguir mayúsculas ni acentos).</summary>
    ServerNameTaken = 4,
    /// <summary><c>tool_conflict</c> (409): una herramienta repite un nombre ya ofrecido o reservado.</summary>
    ToolConflict = 5,
    /// <summary><c>server_not_found</c> (404).</summary>
    ServerNotFound = 6,
    /// <summary><c>tool_not_found</c> (404).</summary>
    ToolNotFound = 7,
    /// <summary><c>call_not_found</c> (404).</summary>
    CallNotFound = 8,
    /// <summary><c>session_not_found</c> (404).</summary>
    SessionNotFound = 9,
    /// <summary><c>max_wait_out_of_range</c> (400): la espera máxima no está entre 1 y 30.</summary>
    MaxWaitOutOfRange = 10,
    /// <summary><c>already_resolved</c> (409): la llamada ya no está pendiente.</summary>
    AlreadyResolved = 11,
    /// <summary><c>forbidden</c> (403): el usuario no tiene el rol.</summary>
    Forbidden = 12,
    /// <summary><c>unauthenticated</c> (401): no hay sesión en el panel.</summary>
    Unauthenticated = 13,
    /// <summary><c>blocked_by_policy</c> (MCP): error que recibe el agente.</summary>
    BlockedByPolicy = 14,
    /// <summary><c>rejected</c> (MCP): error que recibe el agente.</summary>
    Rejected = 15,
    /// <summary><c>rejected_no_reason</c> (MCP): error que recibe el agente.</summary>
    RejectedNoReason = 16,
    /// <summary><c>expired</c> (MCP): error que recibe el agente.</summary>
    Expired = 17,
    /// <summary><c>server_unavailable</c> (MCP): error que recibe el agente.</summary>
    ServerUnavailable = 18,
    /// <summary><c>invalid_request</c> (400): la petición no es válida (falta un campo, tipo incorrecto, longitud máxima superada o parámetros que no encajan).</summary>
    InvalidRequest = 19,
    /// <summary><c>gateway_unavailable</c> (503): el bff no llega a la gateway o no responde a tiempo.</summary>
    GatewayUnavailable = 20,
    /// <summary><c>server_http_error</c> (MCP): el servidor respondió al reenvío con un HTTP que no es 2xx; el texto lleva el código.</summary>
    ServerHttpError = 21,
    /// <summary><c>server_credential_rejected</c> (422): en el alta o la relectura, el servidor responde 401 o 403: no acepta la credencial, o la pide y no se indicó. Sin <c>reason</c>.</summary>
    ServerCredentialRejected = 22,
}
