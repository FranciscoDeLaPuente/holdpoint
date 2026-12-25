using Holdpoint.Domain;

namespace Holdpoint.Bff.Presentation;

/// <summary>Respuesta de login y de GET /api/auth/me. Los roles viajan como números de <see cref="Role"/>.</summary>
/// <param name="Username">Nombre de usuario.</param>
/// <param name="DisplayName">Nombre para mostrar en el panel.</param>
/// <param name="Roles">Roles del usuario, sin repetidos y en orden.</param>
public sealed record UserResponse(string Username, string DisplayName, IReadOnlyList<Role> Roles);
