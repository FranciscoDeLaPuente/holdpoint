using Holdpoint.Bff.Data;
using Holdpoint.Bff.Presentation;
using Holdpoint.Bff.Services;
using Holdpoint.Bff.Transformers;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Holdpoint.Bff.Controllers;

/// <summary>Servidores MCP registrados (FR-3, AD-10): alta a través de la gateway y lista. Solo para administradores.</summary>
/// <param name="gateway">Cliente de la gateway.</param>
/// <param name="servers">Lecturas de servidores y herramientas.</param>
[Route("api/servers")]
[RequireRoles(Role.Admin)]
public sealed class ServersController(GatewayClient gateway, ServerRepository servers) : ControllerBase
{
    /// <summary>Registra un servidor: valida el cuerpo, pide el alta a la gateway y lee el resultado.</summary>
    /// <param name="request">Nombre y URL del servidor y, si la pide, su credencial.</param>
    /// <param name="cancellationToken">Se activa si el cliente corta la petición.</param>
    /// <returns>201 con el servidor y sus herramientas; el error de la gateway traducido; 400 si el cuerpo no vale; 503 si no hay gateway.</returns>
    [HttpPost]
    [RequireJsonBody]
    [EndpointSummary("Registers an MCP server")]
    [EndpointDescription("Admin only. The bff forwards the registration to the gateway, which connects to the server, reads its tools and saves everything atomically. The credential is never returned: only hasCredential.")]
    [ProducesResponseType<ServerDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, ProblemFactory.ContentType)]
    public async Task<IActionResult> Register([FromBody] RegisterServerRequest request, CancellationToken cancellationToken)
    {
        // Sin [ApiController]: un JSON mal formado o de otro tipo deja ModelState inválido y damos nuestro 400.
        if (!ModelState.IsValid || request is null
            || string.IsNullOrWhiteSpace(request.Name)
            || string.IsNullOrWhiteSpace(request.Url)
            || (request.Credential is not null && string.IsNullOrWhiteSpace(request.Credential)))
        {
            return ProblemFactory.InvalidRequest("name and url are required; credential is optional but cannot be blank; all with the allowed type and length.");
        }

        switch (await gateway.RegisterAsync(request, cancellationToken))
        {
            case GatewayRegisterResult.Registered registered:
                // La gateway ya hizo COMMIT: el bff lee con su propia conexión.
                var server = await servers.FindAsync(registered.Id, cancellationToken)
                    ?? throw new InvalidOperationException($"The gateway created server {registered.Id} but the bff cannot find it.");
                var tools = await servers.ListToolsAsync(registered.Id, cancellationToken);
                return Created($"/api/servers/{registered.Id}", ServerTransformer.ToServerDto(server, tools));
            case GatewayRegisterResult.Rejected { Code: ErrorCode.InvalidRequest }:
                return ProblemFactory.InvalidRequest("The gateway rejected the body.");
            case GatewayRegisterResult.Rejected rejected:
                return ProblemFactory.FromGateway(rejected.Status, rejected.Code, rejected.Reason);
            default:
                return ProblemFactory.GatewayUnavailable();
        }
    }

    /// <summary>Lista los servidores por nombre con su número de herramientas activas.</summary>
    /// <param name="cancellationToken">Se activa si el cliente corta la petición.</param>
    /// <returns>200 con la lista (vacía si no hay servidores).</returns>
    [HttpGet]
    [EndpointSummary("Lists the registered servers")]
    [EndpointDescription("Admin only. Servers ordered by name, with the number of their active tools.")]
    [ProducesResponseType<IReadOnlyList<ServerSummaryDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ContentType)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var rows = await servers.ListAsync(cancellationToken);
        return Ok(rows.Select(ServerTransformer.ToSummaryDto).ToList());
    }
}
