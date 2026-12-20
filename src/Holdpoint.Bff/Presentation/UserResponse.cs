using Holdpoint.Domain;

namespace Holdpoint.Bff.Presentation;

/// <summary>Respuesta de login y de GET /api/auth/me. Los roles viajan como números de <see cref="Role"/>.</summary>
public sealed record UserResponse(string Username, string DisplayName, IReadOnlyList<Role> Roles);
