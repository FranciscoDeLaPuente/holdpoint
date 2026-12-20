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
[Route("api/auth")]
public sealed class AuthController(
    UserStore users,
    SessionRevocations revocations,
    IOptionsMonitor<CookieAuthenticationOptions> cookieOptions) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    public async Task<IActionResult> Login()
    {
        var request = await ReadBodyAsync();
        if (request is not { Username: { Length: > 0 } username, Password: { Length: > 0 } password })
        {
            return ProblemFactory.InvalidRequest("Hacen falta username y password.");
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

    [RequireRoles(Role.Admin, Role.Approver, Role.Auditor)]
    [HttpPost("logout")]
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

    [RequireRoles(Role.Admin, Role.Approver, Role.Auditor)]
    [HttpGet("me")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ContentType)]
    public IActionResult Me() => Ok(UserTransformer.ToResponse(User));

    /// <summary>Lee el cuerpo como JSON; devuelve null si falta o no es JSON.</summary>
    private async Task<LoginRequest?> ReadBodyAsync()
    {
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
