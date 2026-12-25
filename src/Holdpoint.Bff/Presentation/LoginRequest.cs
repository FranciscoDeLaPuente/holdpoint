namespace Holdpoint.Bff.Presentation;

/// <summary>Cuerpo de POST /api/auth/login.</summary>
/// <param name="Username">Nombre de usuario; <c>null</c> si falta en el cuerpo.</param>
/// <param name="Password">Contraseña en claro; <c>null</c> si falta en el cuerpo.</param>
public sealed record LoginRequest(string? Username, string? Password);
