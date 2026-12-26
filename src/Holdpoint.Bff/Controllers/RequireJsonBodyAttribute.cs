using Holdpoint.Bff.Presentation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Holdpoint.Bff.Controllers;

/// <summary>
/// Exige un cuerpo JSON: otro <c>Content-Type</c>, o ninguno, da nuestro 400 <c>invalid_request</c> antes de enlazar el cuerpo.
/// Sin esto, MVC respondería 415 sin <c>ProblemDetails</c>. Como filtro de recursos se ejecuta después de la autorización,
/// así que el 401 y el 403 no cambian.
/// </summary>
/// <remarks>
/// Va en un atributo aparte y no en el controlador: los métodos públicos de un controlador son acciones, y el explorador
/// de la API recorrería sin fin el parámetro <see cref="ResourceExecutingContext"/> al generar el contrato.
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class RequireJsonBodyAttribute : Attribute, IResourceFilter
{
    /// <summary>Responde 400 si la petición no trae un cuerpo JSON.</summary>
    /// <param name="context">Contexto del filtro de recursos.</param>
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (!context.HttpContext.Request.HasJsonContentType())
        {
            context.Result = ProblemFactory.InvalidRequest("The body must be application/json.");
        }
    }

    /// <summary>No hace nada: el filtro solo actúa antes de enlazar el cuerpo.</summary>
    /// <param name="context">Contexto del filtro de recursos.</param>
    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
