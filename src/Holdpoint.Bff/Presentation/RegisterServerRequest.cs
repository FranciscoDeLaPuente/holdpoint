using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Holdpoint.Bff.Presentation;

/// <summary>Cuerpo de POST /api/servers (FR-3). Los límites son los de la base y los que exige el contrato.</summary>
[Description("Body of POST /api/servers (FR-3).")]
public sealed class RegisterServerRequest
{
    /// <summary>Nombre del servidor; único sin distinguir mayúsculas ni acentos.</summary>
    [Description("Server name. Unique ignoring case and accents.")]
    [MinLength(1)]
    [MaxLength(100)]
    public required string Name { get; init; }

    /// <summary>URL HTTP del endpoint MCP del servidor.</summary>
    [Description("HTTP URL of the server MCP endpoint.")]
    [MaxLength(2048)]
    public required string Url { get; init; }

    /// <summary>Credencial del servidor, si la pide. Solo viaja hacia la gateway, que la cifra; nunca vuelve.</summary>
    [Description("Server credential, if the server asks for one. Only the gateway stores it, encrypted; it is never returned.")]
    [MinLength(1)]
    [MaxLength(4096)]
    public string? Credential { get; init; }
}
