namespace Holdpoint.Bff.Presentation;

/// <summary>Cuerpo de POST /api/auth/login.</summary>
public sealed record LoginRequest(string? Username, string? Password);
