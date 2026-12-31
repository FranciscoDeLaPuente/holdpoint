using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Holdpoint.Data.Migrations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

// Las fábricas fijan la configuración como variables de entorno del proceso (como en el contenedor):
// sin paralelismo entre pruebas, ninguna pisa la configuración de otra.
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]

namespace Holdpoint.Gateway.Tests;

/// <summary>
/// Colección de las pruebas que usan PostgreSQL, todas con <c>Category=Integration</c>. El contenedor solo
/// arranca si se ejecuta alguna: al excluirlas (CI de Windows) no hace falta Docker. No corre en paralelo
/// con las demás pruebas.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}

/// <summary>PostgreSQL 18 de Testcontainers, migrado una vez; las pruebas vacían las tablas al empezar.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Image = "postgres:18";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(Image).Build();

    public string GatewayPassword { get; } = "prueba-" + Guid.NewGuid().ToString("N");
    public string BffPassword { get; } = "prueba-" + Guid.NewGuid().ToString("N");
    public string AdminConnectionString => _postgres.GetConnectionString();
    public string Host => $"{_postgres.Hostname}:{_postgres.GetMappedPublicPort(5432)}";
    public string Database => new NpgsqlConnectionStringBuilder(AdminConnectionString).Database!;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        Migrator.Run(AdminConnectionString, new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
            ["HP_BFF_DB_PASSWORD"] = BffPassword,
        });
    }

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    public string RoleConnectionString(string role, string password) => new NpgsqlConnectionStringBuilder
    {
        Host = _postgres.Hostname,
        Port = _postgres.GetMappedPublicPort(5432),
        Database = Database,
        Username = role,
        Password = password,
    }.ConnectionString;

    /// <summary>Vacía servers y tools (si ya existen) para que cada prueba empiece sin filas.</summary>
    public async Task ResetAsync()
    {
        await ExecuteAsync("DO $$ BEGIN IF to_regclass('public.servers') IS NOT NULL THEN TRUNCATE tools, servers CASCADE; END IF; END $$");
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var conn = new NpgsqlConnection(AdminConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<long> CountAsync(string table)
    {
        await using var conn = new NpgsqlConnection(AdminConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand($"SELECT count(*) FROM {table}", conn);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }
}

/// <summary>Gateway en memoria. Las claves y la credencial se generan al ejecutarse (nunca escritas en el código).</summary>
public sealed class GatewayFactory : WebApplicationFactory<Program>
{
    public string ServiceKey { get; } = "prueba-" + Guid.NewGuid().ToString("N");
    public string CredentialKey { get; } = "prueba-" + Guid.NewGuid().ToString("N");
    public string LogDirectory { get; }

    public GatewayFactory(PostgresFixture db, int connectTimeoutSeconds = 10, string? logDirectory = null)
    {
        LogDirectory = logDirectory ?? Path.Combine(Path.GetTempPath(), "hp-gateway-logs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(LogDirectory);
        Set("HP_SERVICE_KEY", ServiceKey);
        Set("HP_GATEWAY_CREDENTIAL_KEY", CredentialKey);
        Set("POSTGRES_HOST", db.Host);
        Set("POSTGRES_DB", db.Database);
        Set("HP_GATEWAY_DB_PASSWORD", db.GatewayPassword);
        Set("HP_LOG_DIRECTORY", LogDirectory);
        Set("HP_GATEWAY_CONNECT_TIMEOUT_SECONDS", connectTimeoutSeconds.ToString());
    }

    private static void Set(string name, string value) => Environment.SetEnvironmentVariable(name, value);

    /// <summary>Cliente con la clave de servicio, o con otra (o sin ella si es <c>null</c>).</summary>
    public HttpClient CreateInternalClient(string? serviceKey = "")
    {
        var client = CreateClient();
        var key = serviceKey == "" ? ServiceKey : serviceKey;
        if (key is not null)
        {
            client.DefaultRequestHeaders.Add("X-Holdpoint-Service-Key", key);
        }
        return client;
    }

    public static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string name, string url, string credential) =>
        client.PostAsync("/internal/servers", new StringContent(
            JsonSerializer.Serialize(new { name, url, credential }), Encoding.UTF8, "application/json"));

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}

public sealed record FakeTool(string Name, bool? ReadOnly = null, bool? Destructive = null);

/// <summary>Servidor MCP falso en Kestrel 127.0.0.1:0, sin estado, con Bearer opcional y registro de peticiones.</summary>
public sealed class FakeMcpServer : IAsyncDisposable
{
    public enum Behaviour { Mcp, AlwaysStatus, PlainOk }

    private readonly WebApplication _app;
    public List<(string Method, string? Authorization)> Requests { get; } = [];
    public Uri Url { get; private set; } = null!;

    private FakeMcpServer(WebApplication app) => _app = app;

    public static async Task<FakeMcpServer> StartAsync(
        string? token = null, IEnumerable<FakeTool>? tools = null, Behaviour behaviour = Behaviour.Mcp, int status = 200)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddMcpServer()
            .WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools((tools ?? []).Select(t => McpServerTool.Create(
                (Func<string>)(() => "ok"),
                new McpServerToolCreateOptions { Name = t.Name, ReadOnly = t.ReadOnly, Destructive = t.Destructive })));
        var app = builder.Build();
        var server = new FakeMcpServer(app);

        app.Use(async (context, next) =>
        {
            var authorization = context.Request.Headers.Authorization.ToString();
            string method = "";
            context.Request.EnableBuffering();
            using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true))
            {
                var body = await reader.ReadToEndAsync();
                try { method = JsonDocument.Parse(body).RootElement.GetProperty("method").GetString() ?? ""; } catch { }
            }
            context.Request.Body.Position = 0;
            lock (server.Requests) server.Requests.Add((method, authorization));

            if (behaviour == Behaviour.AlwaysStatus)
            {
                context.Response.StatusCode = status;
                return;
            }
            if (behaviour == Behaviour.PlainOk)
            {
                context.Response.StatusCode = 200;
                context.Response.ContentType = "text/html";
                await context.Response.WriteAsync("<html>hola</html>");
                return;
            }
            if (token is not null && authorization != "Bearer " + token)
            {
                context.Response.StatusCode = 401;
                return;
            }
            await next();
        });
        app.MapMcp("/mcp");

        await app.StartAsync();
        server.Url = new Uri(new Uri(app.Urls.First()), "/mcp");
        return server;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

/// <summary>Escucha en 127.0.0.1, acepta conexiones y nunca responde (para el plazo agotado).</summary>
public sealed class SilentListener : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly List<TcpClient> _clients = [];

    public SilentListener()
    {
        _listener.Start();
        _ = Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    var client = await _listener.AcceptTcpClientAsync();
                    lock (_clients) _clients.Add(client);
                }
            }
            catch { }
        });
    }

    public Uri Url => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/mcp");

    public void Dispose()
    {
        _listener.Stop();
        lock (_clients) foreach (var c in _clients) c.Dispose();
    }

    /// <summary>URL de un puerto en 127.0.0.1 donde no escucha nadie.</summary>
    public static Uri ClosedPortUrl()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return new Uri($"http://127.0.0.1:{port}/mcp");
    }
}
