using System.Net;
using System.Text.Json;
using Holdpoint.Data.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 1.2: <c>GET /api/servers/{id}</c> con PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class ServerDetailIntegrationTests : IAsyncLifetime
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

    /// <summary>Herramientas activas en orden no alfabético, más una retirada.</summary>
    private static readonly (string Name, int Classification, bool Active)[] TaskTools =
    [
        ("list_tasks", 1, true),
        ("create_task", 2, true),
        ("delete_task", 3, true),
        ("edit_task", 4, true),
        ("old_task", 1, false),
    ];

    /// <summary>Registra el servidor, aplica los ajustes y lo pide como Admin.</summary>
    private async Task<(Guid Id, HttpStatusCode Status, string Body)> GetServerAsync(string? settingsSql = null)
    {
        var id = await ServerApi.InsertServerAsync(AdminConnection, "Gestor de tareas", "http://sample-server:8080/mcp", TaskTools);
        if (settingsSql is not null)
        {
            await using var conn = new NpgsqlConnection(AdminConnection);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(settingsSql, conn);
            Assert.Equal(1, await cmd.ExecuteNonQueryAsync());
        }
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);
        using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Get, $"/api/servers/{id}", cookie));
        return (id, response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static JsonElement Tool(string body, string name) =>
        JsonDocument.Parse(body).RootElement.GetProperty("tools").EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == name);

    private static (int Classification, int ClassificationSource, int Policy, int PolicySource) Effective(JsonElement tool) =>
        (tool.GetProperty("classification").GetInt32(), tool.GetProperty("classificationSource").GetInt32(),
            tool.GetProperty("policy").GetInt32(), tool.GetProperty("policySource").GetInt32());

    [Fact]
    public async Task AC2_un_Admin_recibe_200_Server_con_solo_las_activas_por_nombre_y_su_politica_propuesta()
    {
        var (id, status, body) = await GetServerAsync();

        Assert.Equal(HttpStatusCode.OK, status);
        var server = JsonDocument.Parse(body).RootElement;
        Assert.Equal(id, server.GetProperty("id").GetGuid());
        Assert.True(server.GetProperty("hasCredential").GetBoolean());
        Assert.All(server.EnumerateObject(), p => Assert.True(
            p.Name == "hasCredential" || !p.Name.Contains("credential", StringComparison.OrdinalIgnoreCase),
            $"campo con la credencial: {p.Name}"));

        var tools = server.GetProperty("tools").EnumerateArray().ToList();
        Assert.Equal(
            ["create_task", "delete_task", "edit_task", "list_tasks"],
            tools.Select(t => t.GetProperty("name").GetString()!).ToList());
        foreach (var tool in tools)
        {
            var name = tool.GetProperty("name").GetString()!;
            var classification = TaskTools.Single(t => t.Name == name).Classification;
            Assert.Equal("Descripción de " + name, tool.GetProperty("description").GetString());
            Assert.Equal((classification, 1, classification is 1 or 2 ? 1 : 3, 1), Effective(tool));
        }
    }

    [Fact]
    public async Task AC4a_un_id_que_no_existe_da_404_problem_json_con_code_6_y_server_not_found()
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        using var response = await client.SendAsync(
            Api.WithCookie(HttpMethod.Get, $"/api/servers/{Guid.CreateVersion7()}", cookie));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await Api.JsonAsync(response);
        Assert.Equal(6, problem.GetProperty("code").GetInt32());
        Assert.Equal("server_not_found", problem.GetProperty("codeDesc").GetString());
    }

    [Fact]
    public async Task Matriz_solo_clasificacion_manual_es_Manual_y_la_politica_sigue_propuesta_sobre_ella()
    {
        var (_, status, body) = await GetServerAsync(
            "INSERT INTO tool_settings (tools_id, classification_override, updated_by) " +
            "SELECT id, 2, 'admin' FROM tools WHERE name = 'delete_task'");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal((2, 2, 1, 1), Effective(Tool(body, "delete_task")));
    }

    [Fact]
    public async Task Matriz_solo_politica_manual_es_Manual_y_la_clasificacion_sigue_derivada()
    {
        var (_, status, body) = await GetServerAsync(
            "INSERT INTO tool_settings (tools_id, policy_override, updated_by) " +
            "SELECT id, 2, 'admin' FROM tools WHERE name = 'list_tasks'");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal((1, 1, 2, 2), Effective(Tool(body, "list_tasks")));
    }
}
