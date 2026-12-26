using System.ComponentModel;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Presentation;

/// <summary>Respuesta de login y de GET /api/auth/me. Los roles viajan como números de <see cref="Role"/>.</summary>
/// <param name="Username">Nombre de usuario.</param>
/// <param name="DisplayName">Nombre para mostrar en el panel.</param>
/// <param name="Roles">Roles del usuario, sin repetidos y en orden.</param>
[Description("Response of login and of GET /api/auth/me. Roles travel as Role numbers.")]
public sealed record UserResponse(
    [property: Description("User name.")] string Username,
    [property: Description("Name shown in the panel.")] string DisplayName,
    [property: Description("Roles of the user, without duplicates and in order.")] IReadOnlyList<Role> Roles);
