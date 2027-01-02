using System.Net;
using System.Text;
using System.Text.Json;
using Holdpoint.Data.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Huecos de pruebas de la revisión de la historia 2.2, con PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class ToolClassificationReviewTests : IAsyncLifetime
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
    public async Task Revision_una_retirada_sin_confirmar_no_hace_esperar_a_la_clasificacion_y_confirmada_da_404()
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
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        async Task<HttpResponseMessage> PutAsync(int classification)
        {
            var request = Api.WithCookie(HttpMethod.Put, $"/api/tools/{id}/classification", cookie);
            request.Content = new StringContent(
                JsonSerializer.Serialize(new { classification }), Encoding.UTF8, "application/json");
            // Un guardado que esperase a un bloqueo se quedaría colgado: el plazo lo convierte en fallo.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            return await client.SendAsync(request, timeout.Token);
        }

        // La relectura de la gateway a medias: la retirada está hecha y sin confirmar.
        await using var transaction = await conn.BeginTransactionAsync();
        await using var retire = new NpgsqlCommand(
            $"UPDATE tools SET is_active = false, retired_at = clock_timestamp() WHERE id = '{id}'", conn, transaction);
        Assert.Equal(1, await retire.ExecuteNonQueryAsync());

        using (var during = await PutAsync(2))
        {
            Assert.Equal(HttpStatusCode.OK, during.StatusCode);
            var tool = await Api.JsonAsync(during);
            Assert.Equal(2, tool.GetProperty("classification").GetInt32());
            Assert.Equal(2, tool.GetProperty("classificationSource").GetInt32());
        }

        await transaction.CommitAsync();

        using var after = await PutAsync(1);
        Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
        Assert.Equal("application/problem+json", after.Content.Headers.ContentType?.MediaType);
        Assert.Equal(7, (await Api.JsonAsync(after)).GetProperty("code").GetInt32());

        // El ajuste se conserva por si reaparece.
        await using var read = new NpgsqlCommand(
            $"SELECT classification_override FROM tool_settings WHERE tools_id = '{id}'", conn);
        Assert.Equal((short)2, await read.ExecuteScalarAsync());
    }
}
