using System.Security.Claims;
using Holdpoint.Bff.Presentation;
using Holdpoint.Bff.Services;
using Holdpoint.Bff.Transformers;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Holdpoint.Bff.Controllers;

/// <summary>Acceso al panel (FR-1, AD-14): login, logout y usuario actual.</summary>
/// <param name="users">Usuarios configurados.</param>
/// <param name="revocations">Sesiones cerradas con logout.</param>
/// <param name="cookieOptions">Opciones de la cookie, de las que sale su caducidad.</param>
[Route("api/auth")]
public sealed class AuthController(
    UserStore users,
    SessionRevocations revocations,
    IOptionsMonitor<CookieAuthenticationOptions> cookieOptions) : ControllerBase
{
    /// <summary>Inicia sesión con usuario y contraseña y deja la cookie del panel.</summary>
    /// <returns>200 con el usuario; 400 si falta algún campo; 401 si las credenciales no valen.</returns>
    [AllowAnonymous]
    [HttpPost("login")]
    [EndpointSummary("Signs in")]
    [EndpointDescription("Signs in with username and password and sets the panel cookie.")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    public async Task<IActionResult> Login()
    {
        var request = await ReadBodyAsync();
        if (request is not { Username: { Length: > 0 } username, Password: { Length: > 0 } password })
        {
            return ProblemFactory.InvalidRequest("username and password are required.");
        }

        var user = users.Authenticate(username, password);
        if (user is null)
        {
            return ProblemFactory.InvalidCredentials();
        }

        var principal = UserTransformer.ToPrincipal(user, Guid.NewGuid().ToString("N"));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        return Ok(UserTransformer.ToResponse(user));
    }

    /// <summary>Cierra la sesión: revoca su identificador, para que la cookie ya no valga aunque se reenvíe, y la borra.</summary>
    /// <returns>204 sin contenido; 401 si no hay sesión.</returns>
    [RequireRoles(Role.Admin, Role.Approver, Role.Auditor)]
    [HttpPost("logout")]
    [EndpointSummary("Signs out")]
    [EndpointDescription("Revokes the session id so the cookie stops working even if it is replayed, and deletes it.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    public async Task<IActionResult> Logout()
    {
        var sessionId = User.FindFirstValue(UserTransformer.SessionIdClaim);
        if (sessionId is not null)
        {
            var options = cookieOptions.Get(CookieAuthenticationDefaults.AuthenticationScheme);
            revocations.Revoke(sessionId, DateTimeOffset.UtcNow + options.ExpireTimeSpan);
        }
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    /// <summary>Devuelve el usuario de la sesión actual.</summary>
    /// <returns>200 con el usuario; 401 si no hay sesión.</returns>
    [RequireRoles(Role.Admin, Role.Approver, Role.Auditor)]
    [HttpGet("me")]
    [EndpointSummary("Current user")]
    [EndpointDescription("Returns the user of the current session.")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    public IActionResult Me() => Ok(UserTransformer.ToResponse(User));

    /// <summary>Lee el cuerpo como JSON; devuelve null si falta o no es JSON.</summary>
    private async Task<LoginRequest?> ReadBodyAsync()
    {
        // Se lee a mano, sin [ApiController], para que un cuerpo ausente o mal formado dé nuestro 400 con ProblemDetails.
        try
        {
            return await Request.ReadFromJsonAsync<LoginRequest>();
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }
}
