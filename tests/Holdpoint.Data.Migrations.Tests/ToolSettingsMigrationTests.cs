using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Data.Migrations.Tests;

/// <summary>Historia 1.2: la tabla <c>tool_settings</c>, sus permisos y sus CHECK, contra PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class ToolSettingsMigrationTests : IAsyncLifetime
{
    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    private string Admin => _postgres.GetConnectionString();
    private string Gateway => ConnectionStringFor("hp_gateway", GatewayPassword);
    private string Bff => ConnectionStringFor("hp_bff", BffPassword);

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private string ConnectionStringFor(string user, string password)
        => new NpgsqlConnectionStringBuilder(Admin) { Username = user, Password = password, Pooling = false }.ConnectionString;

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task AssertSqlStateAsync(string expected, string connectionString, string sql)
    {
        var ex = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(connectionString, sql));
        Assert.True(ex.SqlState == expected, $"{sql}: {ex.SqlState} {ex.MessageText}");
    }

    private static string Insert(string tool, string column, int value) =>
        $"INSERT INTO tool_settings (tools_id, {column}, updated_by) SELECT id, {value}, 'admin' FROM tools WHERE name = '{tool}'";

    [Fact]
    public async Task AC6_hp_bff_inserta_y_actualiza_sin_borrar_hp_gateway_solo_lee_y_los_CHECK_rechazan_fuera_de_rango()
    {
        Migrator.Run(Admin, new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
            ["HP_BFF_DB_PASSWORD"] = BffPassword,
        });
        await ExecuteAsync(Gateway,
            "INSERT INTO servers (id, name, url, tools_read_at) " +
            "VALUES ('00000000-0000-0000-0000-000000000001', 's', 'http://servidor/mcp', clock_timestamp())");
        foreach (var tool in new[] { "uno", "dos" })
        {
            await ExecuteAsync(Gateway,
                "INSERT INTO tools (id, servers_id, name, input_schema, derived_classification) " +
                $"VALUES (gen_random_uuid(), '00000000-0000-0000-0000-000000000001', '{tool}', '{{}}'::jsonb, 1)");
        }

        // hp_bff inserta y actualiza, pero no borra.
        await ExecuteAsync(Bff, Insert("uno", "policy_override", 1));
        await ExecuteAsync(Bff, "UPDATE tool_settings SET policy_override = 2, classification_override = 2");
        await AssertSqlStateAsync(PostgresErrorCodes.InsufficientPrivilege, Bff, "DELETE FROM tool_settings");

        // hp_gateway lee, pero no escribe.
        await ExecuteAsync(Gateway, "SELECT tools_id, classification_override, policy_override FROM tool_settings");
        await AssertSqlStateAsync(PostgresErrorCodes.InsufficientPrivilege, Gateway, Insert("dos", "policy_override", 1));
        await AssertSqlStateAsync(PostgresErrorCodes.InsufficientPrivilege, Gateway, "UPDATE tool_settings SET policy_override = 1");
        await AssertSqlStateAsync(PostgresErrorCodes.InsufficientPrivilege, Gateway, "DELETE FROM tool_settings");

        // Los CHECK de rango.
        foreach (var value in new[] { 0, 5 })
        {
            await AssertSqlStateAsync(PostgresErrorCodes.CheckViolation, Bff, Insert("dos", "classification_override", value));
        }
        foreach (var value in new[] { 0, 4 })
        {
            await AssertSqlStateAsync(PostgresErrorCodes.CheckViolation, Bff, Insert("dos", "policy_override", value));
        }
    }
}
