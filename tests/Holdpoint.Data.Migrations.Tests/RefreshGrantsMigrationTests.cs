using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Data.Migrations.Tests;

/// <summary>Historia 1.3: los permisos por columnas que necesita la relectura, contra PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class RefreshGrantsMigrationTests : IAsyncLifetime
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

    private static async Task AssertAllowedAsync(string connectionString, string sql)
    {
        var ex = await Record.ExceptionAsync(() => ExecuteAsync(connectionString, sql));
        Assert.True(ex is null, $"{sql}: {ex?.Message}");
    }

    private static async Task AssertDeniedAsync(string connectionString, string sql)
    {
        var ex = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(connectionString, sql));
        Assert.True(ex.SqlState == PostgresErrorCodes.InsufficientPrivilege, $"{sql}: {ex.SqlState} {ex.MessageText}");
    }

    [Fact]
    public async Task Regla_hp_gateway_solo_actualiza_las_columnas_de_la_relectura_y_hp_bff_ninguna()
    {
        Migrator.Run(Admin, new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
            ["HP_BFF_DB_PASSWORD"] = BffPassword,
        });

        await AssertAllowedAsync(Gateway, "SELECT id FROM servers FOR NO KEY UPDATE");
        await AssertAllowedAsync(Gateway, "UPDATE servers SET tools_read_at = clock_timestamp()");
        foreach (var column in new[] { "description", "input_schema", "annotations", "derived_classification", "is_active", "retired_at" })
        {
            await AssertAllowedAsync(Gateway, $"UPDATE tools SET {column} = {column}");
        }

        foreach (var column in new[] { "name", "url", "credential_encrypted" })
        {
            await AssertDeniedAsync(Gateway, $"UPDATE servers SET {column} = {column}");
        }
        foreach (var column in new[] { "name", "servers_id" })
        {
            await AssertDeniedAsync(Gateway, $"UPDATE tools SET {column} = {column}");
        }
        foreach (var column in new[] { "tools_id", "classification_override", "policy_override", "updated_by", "updated_at" })
        {
            await AssertDeniedAsync(Gateway, $"UPDATE tool_settings SET {column} = {column}");
        }

        // hp_bff no escribe ni servers ni tools: se prueban todas las columnas, por si un permiso fuera solo de una.
        foreach (var column in new[] { "id", "name", "url", "credential_encrypted", "created_at", "tools_read_at" })
        {
            await AssertDeniedAsync(Bff, $"UPDATE servers SET {column} = DEFAULT");
        }
        foreach (var column in new[]
        {
            "id", "servers_id", "name", "description", "input_schema", "annotations",
            "derived_classification", "is_active", "discovered_at", "retired_at",
        })
        {
            await AssertDeniedAsync(Bff, $"UPDATE tools SET {column} = DEFAULT");
        }
    }
}
