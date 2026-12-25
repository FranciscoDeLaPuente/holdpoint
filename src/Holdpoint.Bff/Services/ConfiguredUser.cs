using Holdpoint.Domain;

namespace Holdpoint.Bff.Services;

/// <summary>Usuario de HP_USERS__n__*. Solo se conserva el hash de la contraseña.</summary>
/// <param name="Username">Nombre de usuario con el que se inicia sesión.</param>
/// <param name="DisplayName">Nombre para mostrar en el panel.</param>
/// <param name="PasswordHash">Hash de la contraseña; la contraseña en claro se descarta al arrancar.</param>
/// <param name="Roles">Roles del usuario.</param>
public sealed record ConfiguredUser(string Username, string DisplayName, string PasswordHash, IReadOnlyList<Role> Roles);
