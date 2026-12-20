using System.Security.Claims;
using Holdpoint.Bff.Presentation;
using Holdpoint.Bff.Services;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Transformers;

/// <summary>Convierte entre el usuario configurado, los claims de la cookie y la respuesta de la API.</summary>
public static class UserTransformer
{
    public const string DisplayNameClaim = "display_name";
    public const string SessionIdClaim = "session_id";

    public static ClaimsPrincipal ToPrincipal(ConfiguredUser user, string sessionId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, user.Username),
            new(DisplayNameClaim, user.DisplayName),
            new(SessionIdClaim, sessionId),
        };
        claims.AddRange(user.Roles.Select(r => new Claim(ClaimTypes.Role, ((int)r).ToString())));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookies", ClaimTypes.Name, ClaimTypes.Role));
    }

    public static UserResponse ToResponse(ConfiguredUser user) =>
        new(user.Username, user.DisplayName, user.Roles);

    public static UserResponse ToResponse(ClaimsPrincipal principal) =>
        new(
            principal.Identity?.Name ?? "",
            principal.FindFirstValue(DisplayNameClaim) ?? "",
            principal.FindAll(ClaimTypes.Role).Select(c => (Role)int.Parse(c.Value)).ToList());
}
