using System.Text;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Holdpoint.Bff.Presentation;

/// <summary>Fábrica común de errores <c>ProblemDetails</c> con <c>code</c> y <c>codeDesc</c> (docs/api.md).</summary>
public static class ProblemFactory
{
    /// <summary>Tipo de contenido de los errores (RFC 9457).</summary>
    public const string ContentType = "application/problem+json";

    /// <summary>Crea el <c>ProblemDetails</c> de un error, con <c>code</c> y <c>codeDesc</c> como extensiones.</summary>
    /// <param name="status">Código de estado HTTP.</param>
    /// <param name="code">Código de error estable.</param>
    /// <param name="title">Título legible del error.</param>
    /// <param name="detail">Detalle opcional.</param>
    /// <returns>El problema listo para serializar.</returns>
    public static ProblemDetails Create(int status, ErrorCode code, string title, string? detail = null)
    {
        var problem = new ProblemDetails { Type = "about:blank", Title = title, Status = status, Detail = detail };
        problem.Extensions["code"] = (int)code;
        problem.Extensions["codeDesc"] = CodeDesc(code);
        return problem;
    }

    /// <summary>Igual que <see cref="Create"/>, envuelto en un resultado de MVC con el tipo de contenido de los errores.</summary>
    /// <param name="status">Código de estado HTTP.</param>
    /// <param name="code">Código de error estable.</param>
    /// <param name="title">Título legible del error.</param>
    /// <param name="detail">Detalle opcional.</param>
    /// <returns>El resultado con el estado HTTP indicado.</returns>
    public static ObjectResult Result(int status, ErrorCode code, string title, string? detail = null) =>
        new(Create(status, code, title, detail))
        {
            StatusCode = status,
            ContentTypes = { ContentType },
        };

    /// <summary>Error 400 <c>invalid_request</c>.</summary>
    /// <param name="detail">Qué falla en la petición.</param>
    /// <returns>El resultado 400.</returns>
    public static ObjectResult InvalidRequest(string detail) =>
        Result(StatusCodes.Status400BadRequest, ErrorCode.InvalidRequest, "Invalid request", detail);

    /// <summary>Error 404 <c>server_not_found</c>.</summary>
    /// <returns>El resultado 404.</returns>
    public static ObjectResult ServerNotFound() =>
        Result(StatusCodes.Status404NotFound, ErrorCode.ServerNotFound, "Server not found");

    /// <summary>Error 404 <c>tool_not_found</c>.</summary>
    /// <returns>El resultado 404.</returns>
    public static ObjectResult ToolNotFound() =>
        Result(StatusCodes.Status404NotFound, ErrorCode.ToolNotFound, "Tool not found");

    /// <summary>Error de la gateway traducido: mismo estado, <c>code</c>/<c>codeDesc</c> y, si lo trae, <c>reason</c>/<c>reasonDesc</c>.</summary>
    /// <param name="status">Código de estado HTTP (409 o 422).</param>
    /// <param name="code">Código de error.</param>
    /// <param name="reason">Motivo del fallo de conexión, si lo hay.</param>
    /// <returns>El resultado con el estado indicado.</returns>
    public static ObjectResult FromGateway(int status, ErrorCode code, ConnectionFailureReason? reason)
    {
        var problem = Create(status, code, GatewayTitle(code));
        if (reason is { } r)
        {
            problem.Extensions["reason"] = (int)r;
            problem.Extensions["reasonDesc"] = Snake(r.ToString());
        }
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { ContentType } };
    }

    /// <summary>Error 503 <c>gateway_unavailable</c>: no se llegó a la gateway y no se ha guardado nada.</summary>
    /// <returns>El resultado 503.</returns>
    public static ObjectResult GatewayUnavailable() =>
        Result(StatusCodes.Status503ServiceUnavailable, ErrorCode.GatewayUnavailable, "The gateway is unavailable");

    private static string GatewayTitle(ErrorCode code) => code switch
    {
        ErrorCode.ServerUnreachable => "Could not connect to the server",
        ErrorCode.NotAnMcpServer => "The server does not speak MCP",
        ErrorCode.ServerCredentialRejected => "The server requires a valid credential",
        ErrorCode.ServerNameTaken => "A server with that name already exists",
        ErrorCode.ToolConflict => "A tool repeats a name already offered or reserved",
        _ => "Gateway error",
    };

    /// <summary>Error 401 <c>invalid_credentials</c>.</summary>
    /// <returns>El resultado 401.</returns>
    public static ObjectResult InvalidCredentials() =>
        Result(StatusCodes.Status401Unauthorized, ErrorCode.InvalidCredentials, "Incorrect username or password");

    /// <summary>Respuesta directa para los eventos de la cookie, donde no hay controlador.</summary>
    /// <param name="context">Contexto HTTP donde se escribe la respuesta.</param>
    /// <param name="status">Código de estado HTTP.</param>
    /// <param name="code">Código de error estable.</param>
    /// <param name="title">Título legible del error.</param>
    /// <returns>La tarea que termina al escribir la respuesta.</returns>
    public static Task WriteAsync(HttpContext context, int status, ErrorCode code, string title)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(Create(status, code, title), options: null, contentType: ContentType);
    }

    /// <summary>Nombre del miembro en snake_case: <c>InvalidCredentials</c> pasa a <c>invalid_credentials</c>.</summary>
    /// <param name="code">Código de error.</param>
    /// <returns>El texto declarado del código (<c>codeDesc</c>).</returns>
    public static string CodeDesc(ErrorCode code) => Snake(code.ToString());

    /// <summary>Convierte un nombre de miembro a snake_case.</summary>
    private static string Snake(string name)
    {
        var sb = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
            {
                sb.Append('_');
            }
            sb.Append(char.ToLowerInvariant(name[i]));
        }
        return sb.ToString();
    }
}
