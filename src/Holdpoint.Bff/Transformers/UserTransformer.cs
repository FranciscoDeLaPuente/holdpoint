using System.Security.Claims;
using Holdpoint.Bff.Presentation;
using Holdpoint.Bff.Services;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Transformers;

/// <summary>Convierte entre el usuario configurado, los claims de la cookie y la respuesta de la API.</summary>
public static class UserTransformer
{
    /// <summary>Claim con el nombre para mostrar.</summary>
    public const string DisplayNameClaim = "display_name";
    /// <summary>Claim con el identificador de la sesión, el que se revoca en el logout.</summary>
    public const string SessionIdClaim = "session_id";

    /// <summary>Construye la identidad que se guarda en la cookie. Cada rol va como claim con su número.</summary>
    /// <param name="user">Usuario autenticado.</param>
    /// <param name="sessionId">Identificador nuevo de la sesión.</param>
    /// <returns>La identidad para iniciar sesión.</returns>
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

    /// <summary>Respuesta de la API para un usuario configurado.</summary>
    /// <param name="user">Usuario configurado.</param>
    /// <returns>La respuesta con sus roles.</returns>
    public static UserResponse ToResponse(ConfiguredUser user) =>
        new(user.Username, user.DisplayName, user.Roles);

    /// <summary>Respuesta de la API a partir de los claims de la cookie, sin volver a consultar los usuarios.</summary>
    /// <param name="principal">Identidad de la sesión actual.</param>
    /// <returns>La respuesta con sus roles.</returns>
    public static UserResponse ToResponse(ClaimsPrincipal principal) =>
        new(
            principal.Identity?.Name ?? "",
            principal.FindFirstValue(DisplayNameClaim) ?? "",
            principal.FindAll(ClaimTypes.Role).Select(c => (Role)int.Parse(c.Value)).ToList());
}
