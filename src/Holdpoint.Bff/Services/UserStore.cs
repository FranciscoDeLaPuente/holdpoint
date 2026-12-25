using Holdpoint.Domain;
using Microsoft.AspNetCore.Identity;

namespace Holdpoint.Bff.Services;

/// <summary>
/// Usuarios del panel, leídos de la configuración (HP_USERS__n__NAME, DISPLAY_NAME, PASSWORD y ROLES) al
/// arrancar (AD-14). Calcula el hash de cada contraseña y la descarta. Un usuario incompleto o con un rol
/// desconocido lanza una excepción, y el bff no arranca.
/// </summary>
public sealed class UserStore
{
    private static readonly PasswordHasher<string> Hasher = new();
    private readonly Dictionary<string, ConfiguredUser> _users = new(StringComparer.Ordinal);

    /// <summary>Hash de una contraseña que no existe, para verificar también con un usuario desconocido.</summary>
    public string DummyHash { get; } = Hasher.HashPassword("", Guid.NewGuid().ToString("N"));

    /// <summary>Lee y valida los usuarios de la configuración.</summary>
    /// <param name="configuration">Configuración con la sección <c>HP_USERS</c>.</param>
    /// <exception cref="InvalidOperationException">Un usuario está incompleto, repetido, sin roles o con un rol desconocido.</exception>
    public UserStore(IConfiguration configuration)
    {
        foreach (var section in configuration.GetSection("HP_USERS").GetChildren())
        {
            var name = section["NAME"];
            var displayName = section["DISPLAY_NAME"];
            var password = section["PASSWORD"];
            var rolesText = section["ROLES"];
            // compose pasa siempre HP_USERS__0..3__*: una sección con los cuatro valores vacíos se ignora.
            if (string.IsNullOrEmpty(name) && string.IsNullOrEmpty(displayName)
                && string.IsNullOrEmpty(password) && string.IsNullOrEmpty(rolesText))
            {
                continue;
            }
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(displayName)
                || string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(rolesText))
            {
                throw new InvalidOperationException(
                    $"El usuario HP_USERS__{section.Key} está incompleto: hacen falta NAME, DISPLAY_NAME, PASSWORD y ROLES.");
            }

            var roles = rolesText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(r => ParseRole(section.Key, r))
                .Distinct()
                .Order()
                .ToList();
            if (roles.Count == 0)
            {
                throw new InvalidOperationException($"El usuario HP_USERS__{section.Key} no tiene roles.");
            }
            if (!_users.TryAdd(name, new ConfiguredUser(name, displayName, Hasher.HashPassword(name, password), roles)))
            {
                throw new InvalidOperationException($"El usuario «{name}» está repetido en HP_USERS.");
            }
        }
    }

    private static Role ParseRole(string index, string text)
    {
        // Solo letras: Enum.TryParse aceptaría también números («1»), y los roles se declaran por nombre.
        if (text.All(char.IsLetter) && Enum.TryParse<Role>(text, ignoreCase: true, out var role) && Enum.IsDefined(role))
        {
            return role;
        }
        throw new InvalidOperationException($"Rol desconocido «{text}» en HP_USERS__{index}__ROLES.");
    }

    /// <summary>Busca un usuario por su nombre, distinguiendo mayúsculas.</summary>
    /// <param name="username">Nombre de usuario.</param>
    /// <returns>El usuario, o <c>null</c> si no existe.</returns>
    public ConfiguredUser? Find(string username) => _users.GetValueOrDefault(username);

    /// <summary>Comprueba la contraseña; con un usuario desconocido verifica igualmente un hash y devuelve null.</summary>
    /// <remarks>Verificar siempre un hash iguala el tiempo de respuesta y evita que se pueda saber qué usuarios existen.</remarks>
    /// <param name="username">Nombre de usuario.</param>
    /// <param name="password">Contraseña en claro.</param>
    /// <returns>El usuario si las credenciales son correctas; si no, <c>null</c>.</returns>
    public ConfiguredUser? Authenticate(string username, string password)
    {
        var user = Find(username);
        var result = Hasher.VerifyHashedPassword(username, user?.PasswordHash ?? DummyHash, password);
        return user is not null && result != PasswordVerificationResult.Failed ? user : null;
    }
}
