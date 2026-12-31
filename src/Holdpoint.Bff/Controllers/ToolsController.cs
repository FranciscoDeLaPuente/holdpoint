using System.Security.Claims;
using Holdpoint.Bff.Presentation;
using Holdpoint.Bff.Services;
using Holdpoint.Bff.Transformers;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Holdpoint.Bff.Controllers;

/// <summary>Ajustes del administrador sobre las herramientas (FR-6). Solo para administradores.</summary>
/// <param name="tools">Cambios sobre las herramientas.</param>
[Route("api/tools")]
[RequireRoles(Role.Admin)]
public sealed class ToolsController(ToolService tools) : ControllerBase
{
    /// <summary>Pone la política manual de una herramienta.</summary>
    /// <param name="id">Identificador de la herramienta.</param>
    /// <param name="request">La política.</param>
    /// <param name="cancellationToken">Se activa si el cliente corta la petición.</param>
    /// <returns>200 con la herramienta; 400 si el cuerpo no vale; 404 si no existe, está retirada o el id no es un UUID.</returns>
    [HttpPut("{id}/policy")]
    [RequireJsonBody]
    [EndpointSummary("Sets the policy of a tool")]
    [EndpointDescription("Admin only. Saves the manual policy of an active tool; its classification does not change. The last change wins. A retired tool, or an id that is not a UUID, answers 404 tool_not_found.")]
    [ProducesResponseType<ToolDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ContentType)]
    public async Task<IActionResult> SetPolicy(
        [FromRoute] Guid id, [FromBody] SetToolPolicyRequest request, CancellationToken cancellationToken)
    {
        // El cuerpo se valida antes que el id: si no se pudo leer, `request` llega nulo.
        if (request is null || !Enum.IsDefined(request.Policy))
        {
            return ProblemFactory.InvalidRequest("policy is required and must be one of its values.");
        }

        // Lo único que puede quedar inválido es el id.
        var updatedBy = User.FindFirstValue(UserTransformer.DisplayNameClaim) ?? "";
        var tool = ModelState.IsValid ? await tools.SetPolicyAsync(id, request.Policy, updatedBy, cancellationToken) : null;
        return tool is null ? ProblemFactory.ToolNotFound() : Ok(tool);
    }
}
