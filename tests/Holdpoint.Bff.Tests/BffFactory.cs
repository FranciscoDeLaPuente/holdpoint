using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

// Las fábricas fijan la configuración como variables de entorno del proceso (HP_USERS__n__*, como en
// el contenedor): sin paralelismo entre pruebas, ninguna pisa la configuración de otra.
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]

namespace Holdpoint.Bff.Tests;

/// <summary>Base de datos para el bff: host (admite «host:puerto»), base y contraseña de hp_bff.</summary>
public sealed record BffDatabase(string Host, string Database, string BffPassword);

/// <summary>Un usuario de HP_USERS__n__*; un valor vacío se pasa tal cual, como hace compose.</summary>
public sealed record UserSpec(string Name, string DisplayName, string Password, string Roles);

/// <summary>
/// bff en memoria. Los usuarios y las contraseñas se generan al ejecutarse (nunca escritos en el código).
/// Sin <see cref="BffDatabase"/>, las claves de Data Protection van a un repositorio en memoria y la
/// base apunta a un host que no existe; con ella, el bff usa su propio repositorio sobre PostgreSQL.
/// </summary>
public sealed class BffFactory : WebApplicationFactory<Program>
{
    public const string AllRolesUser = "todo";
    public const string AllRolesDisplayName = "Todos los roles";
    public const string AuditorUser = "auditor";
    public const string AuditorDisplayName = "Auditoría";

    private readonly bool _inMemoryKeys;
    private readonly IReadOnlyList<UserSpec>? _users;
    private readonly string? _environment;

    public string AllRolesPassword { get; }
    public string AuditorPassword { get; }
    public string LogDirectory { get; }

    /// <param name="users">
    /// Si se da, sustituye a los dos usuarios por defecto: se pasan como configuración en memoria (que admite
    /// valores vacíos, a diferencia de las variables de entorno) y se borran las HP_USERS__n__* del proceso.
    /// </param>
    /// <param name="environment">Entorno del host (por defecto, el de WebApplicationFactory: Development).</param>
    public BffFactory(BffDatabase? database = null, string? allRolesPassword = null, string? logDirectory = null,
        IReadOnlyList<UserSpec>? users = null, string? environment = null)
    {
        _inMemoryKeys = database is null;
        _users = users;
        _environment = environment;
        AllRolesPassword = allRolesPassword ?? "prueba-" + Guid.NewGuid().ToString("N");
        AuditorPassword = "prueba-" + Guid.NewGuid().ToString("N");
        LogDirectory = logDirectory ?? Path.Combine(Path.GetTempPath(), "hp-bff-logs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(LogDirectory);

        for (var n = 0; n < 10; n++)
        {
            foreach (var field in new[] { "NAME", "DISPLAY_NAME", "PASSWORD", "ROLES" })
            {
                Environment.SetEnvironmentVariable($"HP_USERS__{n}__{field}", null);
            }
        }

        if (users is null)
        {
            Set("HP_USERS__0__NAME", AllRolesUser);
            Set("HP_USERS__0__DISPLAY_NAME", AllRolesDisplayName);
            Set("HP_USERS__0__PASSWORD", AllRolesPassword);
            Set("HP_USERS__0__ROLES", "Admin,Approver,Auditor");
            Set("HP_USERS__1__NAME", AuditorUser);
            Set("HP_USERS__1__DISPLAY_NAME", AuditorDisplayName);
            Set("HP_USERS__1__PASSWORD", AuditorPassword);
            Set("HP_USERS__1__ROLES", "Auditor");
        }

        Set("POSTGRES_HOST", database?.Host ?? "hp-no-existe.invalid");
        Set("POSTGRES_DB", database?.Database ?? "holdpoint");
        Set("HP_BFF_DB_PASSWORD", database?.BffPassword ?? "prueba-" + Guid.NewGuid().ToString("N"));
        Set("HP_LOG_DIRECTORY", LogDirectory);
    }

    private static void Set(string name, string value) => Environment.SetEnvironmentVariable(name, value);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (_environment is not null)
        {
            builder.UseEnvironment(_environment);
        }
        if (_users is not null)
        {
            var settings = new Dictionary<string, string?>();
            for (var n = 0; n < _users.Count; n++)
            {
                settings[$"HP_USERS:{n}:NAME"] = _users[n].Name;
                settings[$"HP_USERS:{n}:DISPLAY_NAME"] = _users[n].DisplayName;
                settings[$"HP_USERS:{n}:PASSWORD"] = _users[n].Password;
                settings[$"HP_USERS:{n}:ROLES"] = _users[n].Roles;
            }
            builder.ConfigureAppConfiguration(c => c.AddInMemoryCollection(settings));
        }
        if (_inMemoryKeys)
        {
            builder.ConfigureTestServices(services =>
                services.Configure<KeyManagementOptions>(o => o.XmlRepository = new InMemoryXmlRepository()));
        }
    }

    /// <summary>Cliente HTTPS sin redirecciones ni gestión de cookies: la cookie se envía a mano.</summary>
    public HttpClient CreateApiClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = false,
    });
}

/// <summary>Repositorio de claves en memoria para las pruebas sin PostgreSQL.</summary>
internal sealed class InMemoryXmlRepository : IXmlRepository
{
    private readonly List<XElement> _elements = [];

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        lock (_elements)
        {
            return _elements.Select(e => new XElement(e)).ToList();
        }
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        lock (_elements)
        {
            _elements.Add(new XElement(element));
        }
    }
}

/// <summary>Ayudantes para las peticiones al bff.</summary>
internal static class Api
{
    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password) =>
        client.PostAsync("/api/auth/login", new StringContent(
            JsonSerializer.Serialize(new { username, password }), Encoding.UTF8, "application/json"));

    public static HttpRequestMessage WithCookie(HttpMethod method, string path, string? cookie)
    {
        var request = new HttpRequestMessage(method, path);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }
        return request;
    }

    /// <summary>Cabeceras Set-Cookie de la respuesta (vacío si no hay).</summary>
    public static IReadOnlyList<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values.ToList() : [];

    /// <summary>El par «nombre=valor» de la primera cookie emitida, para reenviarla en «Cookie».</summary>
    public static string SessionCookie(HttpResponseMessage response)
    {
        var cookies = SetCookies(response);
        Assert.NotEmpty(cookies);
        return cookies[0].Split(';')[0].Trim();
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
