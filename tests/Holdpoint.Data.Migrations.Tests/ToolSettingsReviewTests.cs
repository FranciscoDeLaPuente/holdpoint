using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Data.Migrations.Tests;

/// <summary>Historia 1.2, huecos de la revisión: los límites válidos de los CHECK de <c>tool_settings</c>.</summary>
[Trait("Category", "Integration")]
public sealed class ToolSettingsReviewTests : IAsyncLifetime
{
    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task Revision_los_CHECK_aceptan_los_limites_validos_de_clasificacion_y_politica()
    {
        Migrator.Run(_postgres.GetConnectionString(), new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
            ["HP_BFF_DB_PASSWORD"] = BffPassword,
        });
        await using var conn = new NpgsqlConnection(_postgres.GetConnectionString());
        await conn.OpenAsync();
        async Task ExecuteAsync(string sql)
        {
            await using var cmd = new NpgsqlCommand(sql, conn);
            Assert.Equal(1, await cmd.ExecuteNonQueryAsync());
        }
        await ExecuteAsync(
            "INSERT INTO servers (id, name, url, tools_read_at) " +
            "VALUES ('00000000-0000-0000-0000-000000000001', 's', 'http://servidor/mcp', clock_timestamp())");

        // Una herramienta por valor, porque tools_id es la clave primaria de tool_settings.
        (string Column, int Value)[] limits =
            [("classification_override", 1), ("classification_override", 4), ("policy_override", 1), ("policy_override", 3)];
        foreach (var (column, value) in limits)
        {
            var tool = $"{column}_{value}";
            await ExecuteAsync(
                "INSERT INTO tools (id, servers_id, name, input_schema, derived_classification) " +
                $"VALUES (gen_random_uuid(), '00000000-0000-0000-0000-000000000001', '{tool}', '{{}}'::jsonb, 1)");
            await ExecuteAsync(
                $"INSERT INTO tool_settings (tools_id, {column}, updated_by) SELECT id, {value}, 'admin' FROM tools WHERE name = '{tool}'");
        }
    }
}
