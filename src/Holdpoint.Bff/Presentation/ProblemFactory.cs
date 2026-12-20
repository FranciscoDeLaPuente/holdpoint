using System.Text;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Holdpoint.Bff.Presentation;

/// <summary>Fábrica común de errores <c>ProblemDetails</c> con <c>code</c> y <c>codeDesc</c> (docs/api.md).</summary>
public static class ProblemFactory
{
    public const string ContentType = "application/problem+json";

    public static ProblemDetails Create(int status, ErrorCode code, string title, string? detail = null)
    {
        var problem = new ProblemDetails { Type = "about:blank", Title = title, Status = status, Detail = detail };
        problem.Extensions["code"] = (int)code;
        problem.Extensions["codeDesc"] = CodeDesc(code);
        return problem;
    }

    public static ObjectResult Result(int status, ErrorCode code, string title, string? detail = null) =>
        new(Create(status, code, title, detail))
        {
            StatusCode = status,
            ContentTypes = { ContentType },
        };

    public static ObjectResult InvalidRequest(string detail) =>
        Result(StatusCodes.Status400BadRequest, ErrorCode.InvalidRequest, "Petición no válida", detail);

    public static ObjectResult InvalidCredentials() =>
        Result(StatusCodes.Status401Unauthorized, ErrorCode.InvalidCredentials, "Usuario o contraseña incorrectos");

    /// <summary>Respuesta directa para los eventos de la cookie, donde no hay controlador.</summary>
    public static Task WriteAsync(HttpContext context, int status, ErrorCode code, string title)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(Create(status, code, title), options: null, contentType: ContentType);
    }

    /// <summary>Nombre del miembro en snake_case: <c>InvalidCredentials</c> pasa a <c>invalid_credentials</c>.</summary>
    public static string CodeDesc(ErrorCode code)
    {
        var name = code.ToString();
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
