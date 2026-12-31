using System.Net;
using System.Reflection;
using System.Text.Json;
using Holdpoint.Data.Migrations;
using Holdpoint.Domain;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>
/// Historia 1.1 (spec 1.1.2), AC-1, AC-7, AC-11 y AC-18: alta y lista de servidores con PostgreSQL 18 real
/// y un doble de la gateway que inserta las filas como lo haría ella.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ServerIntegrationTests : IAsyncLifetime
{
    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    private string AdminConnection => _postgres.GetConnectionString();

    private BffDatabase Database => new(
        $"{_postgres.Hostname}:{_postgres.GetMappedPublicPort(5432)}",
        new NpgsqlConnectionStringBuilder(AdminConnection).Database!, BffPassword);

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        Migrator.Run(AdminConnection, new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
            ["HP_BFF_DB_PASSWORD"] = BffPassword,
        });
    }

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private async Task ResetAsync()
    {
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("TRUNCATE tools, servers CASCADE", conn);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Las cinco herramientas activas de «Gestor de tareas» más una retirada.</summary>
    private static readonly (string Name, int Classification, bool Active)[] TaskTools =
    [
        ("list_tasks", 1, true),
        ("create_task", 2, true),
        ("delete_task", 3, true),
        ("edit_task", 4, true),
        ("archive_task", 3, true),
        ("old_task", 1, false),
    ];

    private static int ExpectedPolicy(int classification) => classification is 1 or 2 ? 1 : 3;

    [Fact]
    public async Task AC1_un_Admin_registra_un_servidor_y_recibe_201_Server_con_hasCredential_y_sin_la_credencial()
    {
        await ResetAsync();
        var credential = "prueba-" + Guid.NewGuid().ToString("N");
        var url = "http://sample-server:8080/mcp";
        Guid serverId = default;
        await using var gateway = await FakeGateway.StartAsync(async (_, context) =>
        {
            serverId = await ServerApi.InsertServerAsync(AdminConnection, "Gestor de tareas", url, TaskTools);
            await FakeGateway.Created(context, serverId);
        });
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        using var response = await ServerApi.PostAsync(client, cookie, ServerApi.Body("Gestor de tareas", url, credential));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/servers/{serverId}", response.Headers.Location?.OriginalString);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(credential, text);
        var server = JsonDocument.Parse(text).RootElement;
        Assert.Equal(serverId, server.GetProperty("id").GetGuid());
        Assert.Equal("Gestor de tareas", server.GetProperty("name").GetString());
        Assert.Equal(url, server.GetProperty("url").GetString());
        Assert.True(server.GetProperty("hasCredential").GetBoolean());
        Assert.NotEqual(default, server.GetProperty("toolsReadAt").GetDateTimeOffset());
        Assert.All(server.EnumerateObject(), p => Assert.True(
            p.Name == "hasCredential" || !p.Name.Contains("credential", StringComparison.OrdinalIgnoreCase),
            $"campo con la credencial: {p.Name}"));

        var tools = server.GetProperty("tools").EnumerateArray().ToList();
        Assert.Equal(
            TaskTools.Where(t => t.Active).Select(t => t.Name).Order().ToList(),
            tools.Select(t => t.GetProperty("name").GetString()!).Order().ToList());
        foreach (var tool in tools)
        {
            var name = tool.GetProperty("name").GetString()!;
            var classification = TaskTools.Single(t => t.Name == name).Classification;
            Assert.NotEqual(Guid.Empty, tool.GetProperty("id").GetGuid());
            Assert.Equal("Descripción de " + name, tool.GetProperty("description").GetString());
            Assert.Equal(classification, tool.GetProperty("classification").GetInt32());
            Assert.Equal(1, tool.GetProperty("classificationSource").GetInt32());
            Assert.Equal(ExpectedPolicy(classification), tool.GetProperty("policy").GetInt32());
            Assert.Equal(1, tool.GetProperty("policySource").GetInt32());
        }
    }

    [Fact]
    public async Task AC7_la_credencial_no_aparece_en_respuestas_ni_logs_y_la_gateway_recibe_la_clave_y_la_credencial_en_el_cuerpo()
    {
        await ResetAsync();
        var credential = "prueba-" + Guid.NewGuid().ToString("N");
        var url = "http://sample-server:8080/mcp";
        var fail = false;
        await using var gateway = await FakeGateway.StartAsync(async (_, context) =>
        {
            if (fail)
            {
                await FakeGateway.Problem(context, 422, ErrorCode.ServerUnreachable, ConnectionFailureReason.Timeout);
                return;
            }
            var id = await ServerApi.InsertServerAsync(AdminConnection, "Gestor de tareas", url, TaskTools);
            await FakeGateway.Created(context, id);
        });
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        var logDirectory = Path.Combine(Path.GetTempPath(), "hp-bff-logs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(logDirectory);

        var stdout = new StringWriter();
        var original = Console.Out;
        var responses = new List<string>();
        Console.SetOut(TextWriter.Synchronized(stdout));
        try
        {
            await using var app = new BffFactory(Database, logDirectory: logDirectory, users: users.Specs);
            using var client = app.CreateApiClient();
            var cookie = await ServerApi.LoginAdminAsync(client, users);
            using var ok = await ServerApi.PostAsync(client, cookie, ServerApi.Body("Gestor de tareas", url, credential));
            responses.Add(await ok.Content.ReadAsStringAsync());
            fail = true;
            using var bad = await ServerApi.PostAsync(client, cookie, ServerApi.Body("Otro servidor", url, credential));
            responses.Add(await bad.Content.ReadAsStringAsync());
        }
        finally
        {
            Console.SetOut(original);
        }

        var files = Directory.GetFiles(logDirectory)
            .Select(f =>
            {
                using var stream = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                return new StreamReader(stream).ReadToEnd();
            });
        var logs = stdout + "\n" + string.Join("\n", files);
        Assert.Contains("/api/servers", logs); // las peticiones sí se registran
        Assert.All(responses, r => Assert.DoesNotContain(credential, r));
        Assert.DoesNotContain(credential, logs);

        Assert.Equal(2, gateway.Count);
        Assert.All(gateway.Requests, r =>
        {
            Assert.Equal(env.ServiceKey, r.ServiceKey);
            Assert.Equal("/internal/servers", r.Path);
            Assert.Equal(credential, JsonDocument.Parse(r.Body).RootElement.GetProperty("credential").GetString());
        });
    }

    [Fact]
    public async Task AC11_GET_servers_lista_por_nombre_con_toolCount_de_las_activas_y_sin_credencial()
    {
        await ResetAsync();
        var users = new RoleUsers();
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        // Sin servidores: lista vacía.
        using (var empty = await ServerApi.GetAsync(client, cookie))
        {
            Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
            Assert.Equal(0, JsonDocument.Parse(await empty.Content.ReadAsStringAsync()).RootElement.GetArrayLength());
        }

        var zeta = await ServerApi.InsertServerAsync(AdminConnection, "Zeta", "http://zeta:8080/mcp",
            [("zeta_uno", 1, true), ("zeta_dos", 2, true), ("zeta_retirada", 3, false)]);
        var alfa = await ServerApi.InsertServerAsync(AdminConnection, "Alfa", "http://alfa:8080/mcp",
            [("alfa_uno", 4, true)]);

        using var response = await ServerApi.GetAsync(client, cookie);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        var list = JsonDocument.Parse(text).RootElement.EnumerateArray().ToList();
        Assert.Equal(["Alfa", "Zeta"], list.Select(s => s.GetProperty("name").GetString()).ToList());
        Assert.Equal([alfa, zeta], list.Select(s => s.GetProperty("id").GetGuid()).ToList());
        Assert.Equal(["http://alfa:8080/mcp", "http://zeta:8080/mcp"], list.Select(s => s.GetProperty("url").GetString()).ToList());
        Assert.Equal([1, 2], list.Select(s => s.GetProperty("toolCount").GetInt32()).ToList());
        Assert.All(list, s =>
        {
            Assert.NotEqual(default, s.GetProperty("toolsReadAt").GetDateTimeOffset());
            Assert.Equal(
                ["id", "name", "toolCount", "toolsReadAt", "url"],
                s.EnumerateObject().Select(p => p.Name).Order().ToList());
        });
        Assert.Equal(0, gateway.Count);
    }

    [Fact]
    public async Task AC18_las_pruebas_del_repositorio_llevan_Category_Integration_y_usan_PostgreSQL_18_de_Testcontainers()
    {
        // La clase lleva el rasgo, y la base es PostgreSQL 18 como hp_bff: el listado la lee con su rol.
        var trait = typeof(ServerIntegrationTests).GetCustomAttributes<TraitAttribute>()
            .Single(t => t.Name == "Category");
        Assert.Equal("Integration", trait.Value);

        await ResetAsync();
        await using (var conn = new NpgsqlConnection(AdminConnection))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand("SHOW server_version_num", conn);
            Assert.StartsWith("18", (string)(await cmd.ExecuteScalarAsync())!);
        }

        await ServerApi.InsertServerAsync(AdminConnection, "Gestor de tareas", "http://sample-server:8080/mcp", TaskTools);
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);
        using var response = await ServerApi.GetAsync(client, cookie);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal(5, list[0].GetProperty("toolCount").GetInt32());
    }
}
