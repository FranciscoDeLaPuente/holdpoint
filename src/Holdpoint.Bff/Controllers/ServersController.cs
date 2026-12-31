using Holdpoint.Bff.Data;
using Holdpoint.Bff.Presentation;
using Holdpoint.Bff.Services;
using Holdpoint.Bff.Transformers;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Holdpoint.Bff.Controllers;

/// <summary>Servidores MCP registrados (FR-3, AD-10): alta y relectura a través de la gateway, lista y lectura. Solo para administradores.</summary>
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
            case GatewayResult.Registered registered:
                // La gateway ya hizo COMMIT: el bff lee con su propia conexión.
                var server = await ReadAsync(registered.Id, cancellationToken)
                    ?? throw new InvalidOperationException($"The gateway created server {registered.Id} but the bff cannot find it.");
                return Created($"/api/servers/{registered.Id}", server);
            case GatewayResult.Rejected { Code: ErrorCode.InvalidRequest }:
                return ProblemFactory.InvalidRequest("The gateway rejected the body.");
            case GatewayResult.Rejected rejected:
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

    /// <summary>Lee un servidor con sus herramientas activas y su clasificación y política efectivas.</summary>
    /// <param name="id">Identificador del servidor.</param>
    /// <param name="cancellationToken">Se activa si el cliente corta la petición.</param>
    /// <returns>200 con el servidor; 404 si no existe o el id no es un UUID.</returns>
    [HttpGet("{id}")]
    [EndpointSummary("Gets a registered server")]
    [EndpointDescription("Admin only. The server with its active tools, ordered by name, each with its effective classification and policy. The credential is never returned: only hasCredential. An id that is not a UUID also answers 404 server_not_found.")]
    [ProducesResponseType<ServerDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ContentType)]
    public async Task<IActionResult> Get([FromRoute] Guid id, CancellationToken cancellationToken)
    {
        // Sin restricción {id:guid}: con ella, el 404 de un id mal formado saldría sin cuerpo.
        var server = ModelState.IsValid ? await ReadAsync(id, cancellationToken) : null;
        return server is null ? ProblemFactory.ServerNotFound() : Ok(server);
    }

    /// <summary>Vuelve a leer las herramientas de un servidor a través de la gateway.</summary>
    /// <param name="id">Identificador del servidor.</param>
    /// <param name="cancellationToken">Se activa si el cliente corta la petición.</param>
    /// <returns>200 con lo que cambió y el servidor; el error de la gateway traducido; 404 si no existe; 503 si no hay gateway.</returns>
    [HttpPost("{id}/refresh")]
    [EndpointSummary("Reads the tools of a server again")]
    [EndpointDescription("Admin only. The gateway connects to the server, compares its tools by name and saves the changes atomically: on any error nothing changes. An id that is not a UUID also answers 404 server_not_found.")]
    [ProducesResponseType<RefreshResultDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, ProblemFactory.ContentType)]
    public async Task<IActionResult> Refresh([FromRoute] Guid id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return ProblemFactory.ServerNotFound();
        }

        switch (await gateway.RefreshAsync(id, cancellationToken))
        {
            case GatewayResult.Refreshed refreshed:
                var server = await ReadAsync(id, cancellationToken)
                    ?? throw new InvalidOperationException($"The gateway refreshed server {id} but the bff cannot find it.");
                return Ok(new RefreshResultDto(refreshed.Added, refreshed.Retired, refreshed.Changed, server));
            case GatewayResult.Rejected { Code: ErrorCode.ServerNotFound }:
                return ProblemFactory.ServerNotFound();
            case GatewayResult.Rejected { Code: not ErrorCode.InvalidRequest } rejected:
                return ProblemFactory.FromGateway(rejected.Status, rejected.Code, rejected.Reason);
            default:
                return ProblemFactory.GatewayUnavailable();
        }
    }

    /// <summary>Lee el servidor y sus herramientas; <see langword="null"/> si no existe.</summary>
    private async Task<ServerDto?> ReadAsync(Guid id, CancellationToken cancellationToken) =>
        await servers.ReadAsync(id, cancellationToken) is { } read
            ? ServerTransformer.ToServerDto(read.Server, read.Tools)
            : null;
}
