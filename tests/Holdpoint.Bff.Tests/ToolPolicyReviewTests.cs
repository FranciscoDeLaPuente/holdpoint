using System.Net;
using System.Text;
using System.Text.Json;
using Holdpoint.Data.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Huecos de pruebas de la revisión de la historia 2.1, con PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class ToolPolicyReviewTests : IAsyncLifetime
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
        await ServerApi.InsertServerAsync(
            AdminConnection, "Gestor de tareas", "http://sample-server:8080/mcp", [("delete_task", 3, true)]);
    }

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task Revision_entre_dos_administradores_vale_el_ultimo_cambio_en_una_sola_fila()
    {
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var find = new NpgsqlCommand("SELECT id FROM tools WHERE name = 'delete_task'", conn);
        var id = (Guid)(await find.ExecuteScalarAsync())!;

        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var first = await ServerApi.LoginAdminAsync(client, users);
        var second = await ServerApi.LoginAdminAsync(client, users, RoleUsers.AllRoles);

        async Task<JsonElement> PutAsync(string cookie, int policy)
        {
            var request = Api.WithCookie(HttpMethod.Put, $"/api/tools/{id}/policy", cookie);
            request.Content = new StringContent(JsonSerializer.Serialize(new { policy }), Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await Api.JsonAsync(response);
        }

        await PutAsync(first, 2);
        var tool = await PutAsync(second, 3);

        Assert.Equal(3, tool.GetProperty("policy").GetInt32());
        Assert.Equal(2, tool.GetProperty("policySource").GetInt32());

        await using var read = new NpgsqlCommand("SELECT tools_id, policy_override, updated_by FROM tool_settings", conn);
        await using var reader = await read.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), "no hay fila en tool_settings");
        Assert.Equal((id, (short)3, "Todos Prueba"), (reader.GetGuid(0), reader.GetInt16(1), reader.GetString(2)));
        Assert.False(await reader.ReadAsync(), "hay más de una fila en tool_settings");
    }
}
