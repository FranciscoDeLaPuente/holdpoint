using Holdpoint.Domain;

namespace Holdpoint.Bff.Services;

/// <summary>Usuario de HP_USERS__n__*. Solo se conserva el hash de la contraseña.</summary>
public sealed record ConfiguredUser(string Username, string DisplayName, string PasswordHash, IReadOnlyList<Role> Roles);
