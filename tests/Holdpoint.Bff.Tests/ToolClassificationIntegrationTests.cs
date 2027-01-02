using System.Net;
using System.Text;
using System.Text.Json;
using Holdpoint.Data.Migrations;
using Microsoft.AspNetCore.Http;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 2.2: <c>PUT /api/tools/{id}/classification</c> con PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class ToolClassificationIntegrationTests : IAsyncLifetime
{
    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();
    private Guid _server;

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
        // edit_task está sin anotar (4); old_task, retirada.
        _server = await ServerApi.InsertServerAsync(
            AdminConnection, "Gestor de tareas", "http://sample-server:8080/mcp",
            [("edit_task", 4, true), ("delete_task", 3, true), ("old_task", 1, false)]);
    }

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private async Task ExecuteAsync(string sql)
    {
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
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

    /// <summary>El bff en memoria y la sesión de un usuario.</summary>
    private sealed record Session(HttpClient Client, string Cookie)
    {
        public async Task<HttpResponseMessage> PutAsync(string id, string? body, string contentType = "application/json")
        {
            var request = Api.WithCookie(HttpMethod.Put, $"/api/tools/{id}/classification", Cookie);
            if (body is not null)
            {
                request.Content = new StringContent(body, Encoding.UTF8, contentType);
            }
            // Un guardado que esperase a un bloqueo se quedaría colgado: el plazo lo convierte en fallo.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            return await Client.SendAsync(request, timeout.Token);
        }
    }

    /// <summary>bff en memoria sobre la base real; <paramref name="send"/> recibe la sesión del usuario dado.</summary>
    private async Task WithBffAsync(
        Func<Session, Task> send, string user = RoleUsers.Admin, Func<HttpContext, Task>? onGateway = null)
    {
        await using var gateway = await FakeGateway.StartAsync(
            (_, context) => onGateway is null ? FakeGateway.Hang(context) : onGateway(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users, user);
        await send(new Session(client, cookie));
    }

    private static string Classification(int classification) => JsonSerializer.Serialize(new { classification });

    private static (int Classification, int ClassificationSource) ClassificationOf(JsonElement tool) =>
        (tool.GetProperty("classification").GetInt32(), tool.GetProperty("classificationSource").GetInt32());

    private static (int Policy, int PolicySource) PolicyOf(JsonElement tool) =>
        (tool.GetProperty("policy").GetInt32(), tool.GetProperty("policySource").GetInt32());

    private static JsonElement Tool(JsonElement server, string name) =>
        server.GetProperty("tools").EnumerateArray().Single(t => t.GetProperty("name").GetString() == name);

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, int code, string context)
    {
        Assert.True(response.StatusCode == status, $"{context}: {(int)response.StatusCode}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(code, (await Api.JsonAsync(response)).GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task AC1_un_Admin_guarda_la_clasificacion_y_recibe_la_herramienta_con_origen_Manual()
    {
        var id = await ToolIdAsync("edit_task");

        await WithBffAsync(async session =>
        {
            using var response = await session.PutAsync(id.ToString(), Classification(2));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var tool = await Api.JsonAsync(response);
            Assert.Equal(id, tool.GetProperty("id").GetGuid());
            Assert.Equal("edit_task", tool.GetProperty("name").GetString());
            Assert.Equal((2, 2), ClassificationOf(tool));
        });

        var setting = await SettingAsync(id);
        Assert.Equal(((short?)2, (short?)null, "Admin Prueba"), (setting.Classification, setting.Policy, setting.UpdatedBy));
    }

    [Fact]
    public async Task AC2a_clasificar_como_normal_propone_permitir_en_la_respuesta_y_en_el_GET()
    {
        var id = await ToolIdAsync("edit_task");

        await WithBffAsync(async session =>
        {
            using var response = await session.PutAsync(id.ToString(), Classification(2));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal((1, 1), PolicyOf(await Api.JsonAsync(response)));

            using var get = await session.Client.SendAsync(
                Api.WithCookie(HttpMethod.Get, $"/api/servers/{_server}", session.Cookie));
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
            Assert.Equal((1, 1), PolicyOf(Tool(await Api.JsonAsync(get), "edit_task")));
        });
    }

    [Fact]
    public async Task AC3a_cambiar_la_clasificacion_no_cambia_la_politica_manual()
    {
        var id = await ToolIdAsync("delete_task");
        await ExecuteAsync($"INSERT INTO tool_settings (tools_id, policy_override, updated_by) VALUES ('{id}', 2, 'otro')");

        await WithBffAsync(async session =>
        {
            using var response = await session.PutAsync(id.ToString(), Classification(1));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal((2, 2), PolicyOf(await Api.JsonAsync(response)));
        });

        Assert.Equal((short?)2, (await SettingAsync(id)).Policy);
    }

    [Fact]
    public async Task AC4_una_relectura_que_cambia_la_derivada_trae_la_clasificacion_manual()
    {
        var id = await ToolIdAsync("delete_task");

        await WithBffAsync(
            async session =>
            {
                using (var put = await session.PutAsync(id.ToString(), Classification(2)))
                {
                    Assert.Equal(HttpStatusCode.OK, put.StatusCode);
                }

                using var response = await session.Client.SendAsync(
                    Api.WithCookie(HttpMethod.Post, $"/api/servers/{_server}/refresh", session.Cookie));

                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var server = (await Api.JsonAsync(response)).GetProperty("server");
                Assert.Equal((2, 2), ClassificationOf(Tool(server, "delete_task")));
            },
            onGateway: async context =>
            {
                // El doble escribe lo que escribiría la gateway: las anotaciones cambian a «solo lectura».
                await ExecuteAsync($"UPDATE tools SET derived_classification = 1 WHERE id = '{id}'");
                await context.Response.WriteAsJsonAsync(
                    new { added = Array.Empty<string>(), retired = Array.Empty<string>(), changed = new[] { "delete_task" } });
            });
    }

    [Fact]
    public async Task AC5b_una_herramienta_retirada_da_404_con_code_7_y_no_cambia_tool_settings()
    {
        var id = await ToolIdAsync("old_task");
        await ExecuteAsync(
            $"INSERT INTO tool_settings (tools_id, classification_override, updated_by) VALUES ('{id}', 3, 'otro')");
        var before = await SettingsAsync();

        await WithBffAsync(async session =>
        {
            using var response = await session.PutAsync(id.ToString(), Classification(2));

            await AssertProblemAsync(response, HttpStatusCode.NotFound, 7, "retirada");
        });

        Assert.Equal(before, await SettingsAsync());
    }

    [Fact]
    public async Task AC5c_un_Approver_o_un_Auditor_recibe_403_con_code_12_y_no_se_guarda_nada()
    {
        var id = await ToolIdAsync("delete_task");

        foreach (var user in new[] { RoleUsers.Approver, RoleUsers.Auditor })
        {
            await WithBffAsync(async session =>
            {
                using var response = await session.PutAsync(id.ToString(), Classification(2));

                await AssertProblemAsync(response, HttpStatusCode.Forbidden, 12, user);
            }, user);
        }

        Assert.Empty(await SettingsAsync());
    }

    [Fact]
    public async Task Matriz_la_misma_clasificacion_que_la_derivada_se_guarda_como_Manual()
    {
        var id = await ToolIdAsync("delete_task");

        await WithBffAsync(async session =>
        {
            using var response = await session.PutAsync(id.ToString(), Classification(3));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal((3, 2), ClassificationOf(await Api.JsonAsync(response)));
        });

        Assert.Equal((short?)3, (await SettingAsync(id)).Classification);
    }

    [Fact]
    public async Task Matriz_ya_tenia_ajustes_se_actualiza_la_fila_y_la_politica_no_cambia()
    {
        var id = await ToolIdAsync("delete_task");
        await ExecuteAsync(
            "INSERT INTO tool_settings (tools_id, policy_override, classification_override, updated_by, updated_at) " +
            $"VALUES ('{id}', 2, 1, 'otro', '2020-01-01T00:00:00Z')");

        await WithBffAsync(async session =>
        {
            // «Sin anotar» también se puede elegir a mano.
            using var response = await session.PutAsync(id.ToString(), Classification(4));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var tool = await Api.JsonAsync(response);
            Assert.Equal((4, 2), ClassificationOf(tool));
            Assert.Equal((2, 2), PolicyOf(tool));
        });

        var setting = await SettingAsync(id);
        Assert.Equal(((short?)2, (short?)4, "Admin Prueba"), (setting.Policy, setting.Classification, setting.UpdatedBy));
        Assert.True(setting.UpdatedAt > new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc), "updated_at no cambió");
        Assert.Single(await SettingsAsync());
    }

    [Fact]
    public async Task Matriz_un_cuerpo_no_valido_da_400_con_code_19_y_no_guarda_nada()
    {
        var id = (await ToolIdAsync("delete_task")).ToString();
        (string? Body, string ContentType)[] cases =
        [
            ("""{ "classification": 0 }""", "application/json"),
            ("""{ "classification": 5 }""", "application/json"),
            ("""{ "classification": 1.5 }""", "application/json"),
            ("""{ "classification": "2" }""", "application/json"),
            ("""{ "classification": "Normal" }""", "application/json"),
            (null, "application/json"),
            ("", "application/json"),
            ("null", "application/json"),
            ("""{ "classification": 2 }""", "text/plain"),
        ];

        await WithBffAsync(async session =>
        {
            foreach (var (body, contentType) in cases)
            {
                using var response = await session.PutAsync(id, body, contentType);
                await AssertProblemAsync(response, HttpStatusCode.BadRequest, 19, $"{contentType} {body ?? "(sin cuerpo)"}");
            }

            // El cuerpo se valida antes que el id.
            using var unknown = await session.PutAsync(Guid.CreateVersion7().ToString(), "{}");
            await AssertProblemAsync(unknown, HttpStatusCode.BadRequest, 19, "id desconocido");
        });

        Assert.Empty(await SettingsAsync());
    }

    [Fact]
    public async Task Matriz_un_id_desconocido_o_que_no_es_un_UUID_da_404_con_code_7_y_no_crea_filas()
    {
        await WithBffAsync(async session =>
        {
            foreach (var id in new[] { Guid.CreateVersion7().ToString(), "x" })
            {
                using var response = await session.PutAsync(id, Classification(2));
                await AssertProblemAsync(response, HttpStatusCode.NotFound, 7, id);
            }
        });

        Assert.Empty(await SettingsAsync());
    }
}
