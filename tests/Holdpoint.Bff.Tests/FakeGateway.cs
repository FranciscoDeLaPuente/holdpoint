using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Holdpoint.Bff.Tests;

/// <summary>Una petición que ha recibido el doble de la gateway.</summary>
public sealed record GatewayRequest(string Method, string Path, string? ServiceKey, string Body);

/// <summary>
/// Doble de la gateway: servidor HTTP real en Kestrel <c>127.0.0.1:0</c>. Graba cabeceras y cuerpo de cada
/// petición y responde lo que se le pida (o se cuelga), sin conocer las clases internas del bff.
/// </summary>
public sealed class FakeGateway : IAsyncDisposable
{
    private readonly WebApplication _app;

    public List<GatewayRequest> Requests { get; } = [];
    public Uri Url { get; private set; } = null!;

    private FakeGateway(WebApplication app) => _app = app;

    public int Count
    {
        get
        {
            lock (Requests)
            {
                return Requests.Count;
            }
        }
    }

    public static async Task<FakeGateway> StartAsync(Func<GatewayRequest, HttpContext, Task> respond)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var gateway = new FakeGateway(app);
        app.Run(async context =>
        {
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
            var request = new GatewayRequest(
                context.Request.Method,
                context.Request.Path,
                context.Request.Headers["X-Holdpoint-Service-Key"].FirstOrDefault(),
                await reader.ReadToEndAsync());
            lock (gateway.Requests)
            {
                gateway.Requests.Add(request);
            }
            try
            {
                await respond(request, context);
            }
            catch (OperationCanceledException)
            {
                // El bff canceló la petición: el doble que se cuelga termina sin más.
            }
        });
        await app.StartAsync();
        gateway.Url = new Uri(app.Urls.First());
        return gateway;
    }

    /// <summary>Responde <c>201 { id }</c>.</summary>
    public static Task Created(HttpContext context, Guid id) =>
        Json(context, StatusCodes.Status201Created, new { id }, "application/json");

    /// <summary>Responde un <c>application/problem+json</c> como el de la gateway, con <c>reason</c> si se da.</summary>
    public static Task Problem(HttpContext context, int status, ErrorCode code, ConnectionFailureReason? reason = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["type"] = "about:blank",
            ["title"] = "Error de la gateway",
            ["status"] = status,
            ["detail"] = "detalle genérico",
            ["code"] = (int)code,
            ["codeDesc"] = Snake(code.ToString()),
        };
        if (reason is { } r)
        {
            body["reason"] = (int)r;
            body["reasonDesc"] = Snake(r.ToString());
        }
        return Json(context, status, body, "application/problem+json");
    }

    /// <summary>No responde hasta que el cliente cancela (o pasan 15 s).</summary>
    public static Task Hang(HttpContext context) => Task.Delay(TimeSpan.FromSeconds(15), context.RequestAborted);

    private static async Task Json(HttpContext context, int status, object body, string contentType)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = contentType;
        await context.Response.WriteAsync(JsonSerializer.Serialize(body));
    }

    /// <summary>Nombre del miembro en snake_case: <c>UnsupportedVersion</c> pasa a <c>unsupported_version</c>.</summary>
    public static string Snake(string name) => Regex.Replace(name, "(?<!^)([A-Z])", "_$1").ToLowerInvariant();

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

/// <summary>Fija las variables de la gateway del bff mientras vive y las borra al acabar (como hace el compose).</summary>
public sealed class GatewayEnv : IDisposable
{
    public string ServiceKey { get; } = "prueba-" + Guid.NewGuid().ToString("N");

    public GatewayEnv(string gatewayUrl, int? timeoutSeconds = null)
    {
        Environment.SetEnvironmentVariable("HP_SERVICE_KEY", ServiceKey);
        Environment.SetEnvironmentVariable("HP_GATEWAY_INTERNAL_URL", gatewayUrl);
        Environment.SetEnvironmentVariable("HP_BFF_GATEWAY_TIMEOUT_SECONDS", timeoutSeconds?.ToString());
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("HP_SERVICE_KEY", null);
        Environment.SetEnvironmentVariable("HP_GATEWAY_INTERNAL_URL", null);
        Environment.SetEnvironmentVariable("HP_BFF_GATEWAY_TIMEOUT_SECONDS", null);
    }
}

/// <summary>Peticiones de servidores al bff y filas que haría la gateway (el doble las inserta como administrador).</summary>
internal static class ServerApi
{
    public static async Task<HttpResponseMessage> PostAsync(HttpClient client, string cookie, string json)
    {
        var request = Api.WithCookie(HttpMethod.Post, "/api/servers", cookie);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.SendAsync(request);
    }

    public static string Body(string name, string url, string credential) =>
        JsonSerializer.Serialize(new { name, url, credential });

    public static Task<HttpResponseMessage> GetAsync(HttpClient client, string cookie) =>
        client.SendAsync(Api.WithCookie(HttpMethod.Get, "/api/servers", cookie));

    public static async Task<string> LoginAdminAsync(HttpClient client, RoleUsers users, string user = RoleUsers.Admin)
    {
        using var login = await Api.LoginAsync(client, user, users.Password);
        Xunit.Assert.Equal(System.Net.HttpStatusCode.OK, login.StatusCode);
        return Api.SessionCookie(login);
    }

    /// <summary>Inserta un servidor y sus herramientas como lo haría la gateway: (nombre, anotaciones, clasificación, activa).</summary>
    public static async Task<Guid> InsertServerAsync(
        string adminConnectionString, string name, string url,
        IEnumerable<(string Name, int Classification, bool Active)> tools)
    {
        var serverId = Guid.CreateVersion7();
        await using var conn = new NpgsqlConnection(adminConnectionString);
        await conn.OpenAsync();
        await using (var cmd = new NpgsqlCommand(
            "INSERT INTO servers (id, name, url, credential_encrypted, tools_read_at) VALUES (@id, @name, @url, @cred, clock_timestamp())", conn))
        {
            cmd.Parameters.AddWithValue("id", serverId);
            cmd.Parameters.AddWithValue("name", name);
            cmd.Parameters.AddWithValue("url", url);
            cmd.Parameters.AddWithValue("cred", Guid.NewGuid().ToByteArray());
            await cmd.ExecuteNonQueryAsync();
        }
        foreach (var tool in tools)
        {
            await using var cmd = new NpgsqlCommand(
                "INSERT INTO tools (id, servers_id, name, description, input_schema, derived_classification, is_active, retired_at) " +
                "VALUES (@id, @server, @name, @description, '{}'::jsonb, @classification, @active, CASE WHEN @active THEN NULL ELSE clock_timestamp() END)", conn);
            cmd.Parameters.AddWithValue("id", Guid.CreateVersion7());
            cmd.Parameters.AddWithValue("server", serverId);
            cmd.Parameters.AddWithValue("name", tool.Name);
            cmd.Parameters.AddWithValue("description", "Descripción de " + tool.Name);
            cmd.Parameters.AddWithValue("classification", (short)tool.Classification);
            cmd.Parameters.AddWithValue("active", tool.Active);
            await cmd.ExecuteNonQueryAsync();
        }
        return serverId;
    }
}
