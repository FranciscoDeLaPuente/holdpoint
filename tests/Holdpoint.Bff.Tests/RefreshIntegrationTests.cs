using System.Globalization;
using System.Net;
using System.Text.Json;
using Holdpoint.Data.Migrations;
using Microsoft.AspNetCore.Http;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 1.3 (bff) con PostgreSQL 18 real. El doble de la gateway escribe lo que escribiría ella.</summary>
[Trait("Category", "Integration")]
public sealed class RefreshIntegrationTests : IAsyncLifetime
{
    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly DateTimeOffset NewReadAt = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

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

    private Task<Guid> InsertServerAsync() => ServerApi.InsertServerAsync(
        AdminConnection, "Gestor de tareas", "http://sample-server:8080/mcp",
        [("list_tasks", 1, true), ("delete_task", 3, true)]);

    private async Task ExecuteAsync(string sql)
    {
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Inserta una herramienta destructiva, o nada más si no se da.</summary>
    private static string InsertTool(Guid server, string name) =>
        "INSERT INTO tools (id, servers_id, name, input_schema, derived_classification) " +
        $"VALUES ('{Guid.CreateVersion7()}', '{server}', '{name}', '{{}}'::jsonb, 3);";

    private static string Retire(string name) =>
        $"UPDATE tools SET is_active = false, retired_at = clock_timestamp() WHERE name = '{name}';";

    private static string SetReadAt(Guid server) =>
        $"UPDATE servers SET tools_read_at = '2030-01-01T00:00:00Z' WHERE id = '{server}';";

    /// <summary>Pide la relectura como Admin: el doble aplica <paramref name="write"/> y responde las listas.</summary>
    private async Task<(Guid Id, JsonElement Body, IReadOnlyList<GatewayRequest> Requests)> RefreshAsync(
        Func<Guid, string> write, string[] added, string[] retired, string[] changed)
    {
        var id = await InsertServerAsync();
        await using var gateway = await FakeGateway.StartAsync(async (_, context) =>
        {
            await ExecuteAsync(write(id));
            await context.Response.WriteAsJsonAsync(new { added, retired, changed });
        });
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);
        using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Post, $"/api/servers/{id}/refresh", cookie));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (id, await Api.JsonAsync(response), [.. gateway.Requests]);
    }

    private static string[] Names(JsonElement body, string property) =>
        [.. body.GetProperty(property).EnumerateArray().Select(e => e.GetString()!)];

    private static string[] ToolNames(JsonElement server) =>
        [.. server.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()!)];

    [Fact]
    public async Task AC1_la_herramienta_nueva_va_en_added_y_sale_en_server_tools_con_su_politica_propuesta()
    {
        var (id, body, requests) = await RefreshAsync(s => InsertTool(s, "purge_tasks"), ["purge_tasks"], [], []);

        var request = Assert.Single(requests);
        Assert.Equal(("POST", $"/internal/servers/{id}/refresh"), (request.Method, request.Path));
        Assert.Equal(["purge_tasks"], Names(body, "added"));
        var tool = body.GetProperty("server").GetProperty("tools").EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "purge_tasks");
        Assert.Equal(1, tool.GetProperty("policySource").GetInt32());
        Assert.Equal(3, tool.GetProperty("policy").GetInt32());
    }

    [Fact]
    public async Task AC2_la_retirada_va_en_retired_y_no_sale_en_server_tools()
    {
        var (_, body, _) = await RefreshAsync(_ => Retire("delete_task"), [], ["delete_task"], []);

        Assert.Equal(["delete_task"], Names(body, "retired"));
        Assert.Equal(["list_tasks"], ToolNames(body.GetProperty("server")));
    }

    [Fact]
    public async Task AC7_la_respuesta_lleva_las_tres_listas_y_el_servidor_con_el_tools_read_at_nuevo()
    {
        var (id, body, _) = await RefreshAsync(
            s => InsertTool(s, "purge_tasks") + Retire("delete_task") + SetReadAt(s),
            ["purge_tasks"], ["delete_task"], ["list_tasks"]);

        Assert.Equal(["purge_tasks"], Names(body, "added"));
        Assert.Equal(["delete_task"], Names(body, "retired"));
        Assert.Equal(["list_tasks"], Names(body, "changed"));
        var server = body.GetProperty("server");
        Assert.Equal(id, server.GetProperty("id").GetGuid());
        Assert.Equal(NewReadAt, server.GetProperty("toolsReadAt").GetDateTimeOffset());
        Assert.Equal(["list_tasks", "purge_tasks"], ToolNames(server));
    }

    [Fact]
    public async Task Matriz_lectura_durante_una_relectura_da_toolsReadAt_y_tools_los_dos_de_antes_o_los_dos_de_despues()
    {
        var id = await InsertServerAsync();
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        async Task<(string ReadAt, string Tools)> GetAsync()
        {
            using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Get, $"/api/servers/{id}", cookie));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var server = await Api.JsonAsync(response);
            return (server.GetProperty("toolsReadAt").GetDateTimeOffset().ToString("O", CultureInfo.InvariantCulture),
                string.Join(",", ToolNames(server)));
        }

        var before = await GetAsync();

        await using var writer = new NpgsqlConnection(AdminConnection);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        async Task WriteAsync(string sql)
        {
            await using var cmd = new NpgsqlCommand(sql, writer, transaction);
            await cmd.ExecuteNonQueryAsync();
        }
        await WriteAsync("LOCK TABLE tools IN ACCESS EXCLUSIVE MODE");

        var reading = GetAsync();
        await using (var watcher = new NpgsqlConnection(AdminConnection))
        {
            await watcher.OpenAsync();
            await using var blocked = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE usename = 'hp_bff' AND wait_event_type = 'Lock'", watcher);
            var limit = DateTime.UtcNow.AddSeconds(10);
            while ((long)(await blocked.ExecuteScalarAsync())! == 0)
            {
                Assert.True(DateTime.UtcNow < limit, "el GET no llegó a quedar bloqueado");
                await Task.Delay(50);
            }
        }
        await WriteAsync(InsertTool(id, "purge_tasks") + Retire("delete_task") + SetReadAt(id));
        await transaction.CommitAsync();

        var during = await reading;
        var after = await GetAsync();
        Assert.NotEqual(before, after);
        Assert.True(during == before || during == after,
            $"lectura mezclada: {during}; antes {before}; después {after}");
    }
}
