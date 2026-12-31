using System.Net;
using System.Text;
using System.Text.Json;
using Holdpoint.Data.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 2.1: <c>PUT /api/tools/{id}/policy</c> con PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class ToolPolicyIntegrationTests : IAsyncLifetime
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
            AdminConnection, "Gestor de tareas", "http://sample-server:8080/mcp",
            [("list_tasks", 1, true), ("delete_task", 3, true), ("old_task", 1, false)]);
    }

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private async Task<int> ExecuteAsync(string sql)
    {
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return await cmd.ExecuteNonQueryAsync();
    }

    private async Task<Guid> ToolIdAsync(string name)
    {
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT id FROM tools WHERE name = @name", conn);
        cmd.Parameters.AddWithValue("name", name);
        return (Guid)(await cmd.ExecuteScalarAsync())!;
    }

    /// <summary>Todo <c>tool_settings</c>, una fila por línea, para compararlo antes y después.</summary>
    private async Task<IReadOnlyList<string>> SettingsAsync()
    {
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT s::text FROM tool_settings s ORDER BY tools_id", conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetString(0));
        }
        return rows;
    }

    private async Task<(short? Policy, short? Classification, string UpdatedBy, DateTime UpdatedAt)> SettingAsync(Guid tool)
    {
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "SELECT policy_override, classification_override, updated_by, updated_at FROM tool_settings WHERE tools_id = @id", conn);
        cmd.Parameters.AddWithValue("id", tool);
        await using var reader = await cmd.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync(), "no hay fila en tool_settings");
        return (reader.IsDBNull(0) ? null : reader.GetInt16(0), reader.IsDBNull(1) ? null : reader.GetInt16(1),
            reader.GetString(2), reader.GetDateTime(3));
    }

    /// <summary>bff en memoria sobre la base real; <paramref name="send"/> recibe un envío ya autenticado como el usuario dado.</summary>
    private async Task WithBffAsync(
        Func<Func<string, string?, string, Task<HttpResponseMessage>>, Task> send, string user = RoleUsers.Admin)
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users, user);
        await send(async (id, body, contentType) =>
        {
            var request = Api.WithCookie(HttpMethod.Put, $"/api/tools/{id}/policy", cookie);
            if (body is not null)
            {
                request.Content = new StringContent(body, Encoding.UTF8, contentType);
            }
            // Un guardado que esperase a un bloqueo se quedaría colgado: el plazo lo convierte en fallo.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            return await client.SendAsync(request, timeout.Token);
        });
    }

    private static string Policy(int policy) => JsonSerializer.Serialize(new { policy });

    private static (int Policy, int PolicySource) PolicyOf(JsonElement tool) =>
        (tool.GetProperty("policy").GetInt32(), tool.GetProperty("policySource").GetInt32());

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, int code, string context)
    {
        Assert.True(response.StatusCode == status, $"{context}: {(int)response.StatusCode}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(code, (await Api.JsonAsync(response)).GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task AC1_un_Admin_guarda_la_politica_y_recibe_la_herramienta_como_Manual()
    {
        var id = await ToolIdAsync("delete_task");

        await WithBffAsync(async put =>
        {
            using var response = await put(id.ToString(), Policy(2), "application/json");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var tool = await Api.JsonAsync(response);
            Assert.Equal(id, tool.GetProperty("id").GetGuid());
            Assert.Equal("delete_task", tool.GetProperty("name").GetString());
            Assert.Equal((2, 2), PolicyOf(tool));
        });

        var setting = await SettingAsync(id);
        Assert.Equal(((short?)2, (short?)null, "Admin Prueba"), (setting.Policy, setting.Classification, setting.UpdatedBy));
    }

    [Fact]
    public async Task AC3a_una_herramienta_retirada_da_404_con_code_7_y_no_cambia_tool_settings()
    {
        var id = await ToolIdAsync("old_task");
        await ExecuteAsync(
            $"INSERT INTO tool_settings (tools_id, policy_override, updated_by) VALUES ('{id}', 3, 'otro')");
        var before = await SettingsAsync();

        await WithBffAsync(async put =>
        {
            using var response = await put(id.ToString(), Policy(2), "application/json");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = await Api.JsonAsync(response);
            Assert.Equal(7, problem.GetProperty("code").GetInt32());
            Assert.Equal("tool_not_found", problem.GetProperty("codeDesc").GetString());
        });

        Assert.Equal(before, await SettingsAsync());
    }

    [Fact]
    public async Task AC5_un_Approver_o_un_Auditor_recibe_403_con_code_12_y_no_se_guarda_nada()
    {
        var id = await ToolIdAsync("delete_task");

        foreach (var user in new[] { RoleUsers.Approver, RoleUsers.Auditor })
        {
            await WithBffAsync(async put =>
            {
                using var response = await put(id.ToString(), Policy(2), "application/json");

                await AssertProblemAsync(response, HttpStatusCode.Forbidden, 12, user);
            }, user);
        }

        Assert.Empty(await SettingsAsync());
    }

    [Fact]
    public async Task Matriz_ya_tenia_ajustes_se_actualiza_la_fila_y_la_clasificacion_sigue_Manual()
    {
        var id = await ToolIdAsync("delete_task");
        await ExecuteAsync(
            "INSERT INTO tool_settings (tools_id, classification_override, updated_by, updated_at) " +
            $"VALUES ('{id}', 2, 'otro', '2020-01-01T00:00:00Z')");

        await WithBffAsync(async put =>
        {
            using var response = await put(id.ToString(), Policy(3), "application/json");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var tool = await Api.JsonAsync(response);
            Assert.Equal((3, 2), PolicyOf(tool));
            Assert.Equal(2, tool.GetProperty("classification").GetInt32());
            Assert.Equal(2, tool.GetProperty("classificationSource").GetInt32());
        });

        var setting = await SettingAsync(id);
        Assert.Equal(((short?)3, (short?)2, "Admin Prueba"), (setting.Policy, setting.Classification, setting.UpdatedBy));
        Assert.True(setting.UpdatedAt > new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc), "updated_at no cambió");
        Assert.Single(await SettingsAsync());
    }

    [Fact]
    public async Task Matriz_la_misma_politica_que_la_propuesta_se_guarda_como_Manual()
    {
        var id = await ToolIdAsync("list_tasks");

        await WithBffAsync(async put =>
        {
            using var response = await put(id.ToString(), Policy(1), "application/json");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal((1, 2), PolicyOf(await Api.JsonAsync(response)));
        });

        Assert.Equal((short?)1, (await SettingAsync(id)).Policy);
    }

    [Fact]
    public async Task Matriz_un_cuerpo_no_valido_da_400_con_code_19_y_no_guarda_nada()
    {
        var id = (await ToolIdAsync("delete_task")).ToString();
        (string? Body, string ContentType)[] cases =
        [
            ("""{ "policy": 0 }""", "application/json"),
            ("""{ "policy": 4 }""", "application/json"),
            ("""{ "policy": 1.5 }""", "application/json"),
            ("""{ "policy": "1" }""", "application/json"),
            ("""{ "policy": "Block" }""", "application/json"),
            (null, "application/json"),
            ("", "application/json"),
            ("null", "application/json"),
            ("""{ "policy": 2 }""", "text/plain"),
        ];

        await WithBffAsync(async put =>
        {
            foreach (var (body, contentType) in cases)
            {
                using var response = await put(id, body, contentType);
                await AssertProblemAsync(response, HttpStatusCode.BadRequest, 19, $"{contentType} {body ?? "(sin cuerpo)"}");
            }

            // El cuerpo se valida antes que el id.
            using var unknown = await put(Guid.CreateVersion7().ToString(), "{}", "application/json");
            await AssertProblemAsync(unknown, HttpStatusCode.BadRequest, 19, "id desconocido");
        });

        Assert.Empty(await SettingsAsync());
    }

    [Fact]
    public async Task Matriz_un_id_desconocido_o_que_no_es_un_UUID_da_404_con_code_7_y_no_crea_filas()
    {
        await WithBffAsync(async put =>
        {
            foreach (var id in new[] { Guid.CreateVersion7().ToString(), "x" })
            {
                using var response = await put(id, Policy(2), "application/json");
                await AssertProblemAsync(response, HttpStatusCode.NotFound, 7, id);
            }
        });

        Assert.Empty(await SettingsAsync());
    }

    [Fact]
    public async Task Matriz_una_retirada_sin_confirmar_no_hace_esperar_al_guardado_y_confirmada_da_404()
    {
        var id = await ToolIdAsync("delete_task");

        await WithBffAsync(async put =>
        {
            // La relectura de la gateway a medias: la retirada está hecha y sin confirmar.
            await using var conn = new NpgsqlConnection(AdminConnection);
            await conn.OpenAsync();
            await using var transaction = await conn.BeginTransactionAsync();
            await using var retire = new NpgsqlCommand(
                $"UPDATE tools SET is_active = false, retired_at = clock_timestamp() WHERE id = '{id}'", conn, transaction);
            Assert.Equal(1, await retire.ExecuteNonQueryAsync());

            using (var during = await put(id.ToString(), Policy(2), "application/json"))
            {
                Assert.Equal(HttpStatusCode.OK, during.StatusCode);
                Assert.Equal((2, 2), PolicyOf(await Api.JsonAsync(during)));
            }

            await transaction.CommitAsync();

            using var after = await put(id.ToString(), Policy(1), "application/json");
            await AssertProblemAsync(after, HttpStatusCode.NotFound, 7, "retirada confirmada");
        });

        // El ajuste se conserva por si reaparece.
        Assert.Equal((short?)2, (await SettingAsync(id)).Policy);
    }
}
