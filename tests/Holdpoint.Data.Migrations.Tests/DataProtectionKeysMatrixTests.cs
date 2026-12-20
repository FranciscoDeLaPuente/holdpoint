using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Data.Migrations.Tests;

/// <summary>Filas de la matriz I/O de la spec 0.5.1 sobre la tabla data_protection_keys, contra PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class DataProtectionKeysMatrixTests : IAsyncLifetime
{
    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        Migrator.Run(_postgres.GetConnectionString(), new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
            ["HP_BFF_DB_PASSWORD"] = BffPassword,
        });
    }

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private string ConnectionStringFor(string user, string password)
        => new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Username = user,
            Password = password,
            Pooling = false,
        }.ConnectionString;

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Matrix_hp_gateway_no_puede_leer_data_protection_keys()
    {
        var ex = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecuteAsync(ConnectionStringFor("hp_gateway", GatewayPassword), "SELECT * FROM data_protection_keys"));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
        Assert.Contains("permission denied", ex.MessageText);
    }

    [Fact]
    public async Task Matrix_friendly_name_repetido_viola_data_protection_keys_friendly_name_key()
    {
        var bff = ConnectionStringFor("hp_bff", BffPassword);
        const string Insert = "INSERT INTO data_protection_keys (id, friendly_name, xml) VALUES (gen_random_uuid(), 'key-repetida', '<key/>')";

        await ExecuteAsync(bff, Insert);
        var ex = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(bff, Insert));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, ex.SqlState);
        Assert.Equal("data_protection_keys_friendly_name_key", ex.ConstraintName);
    }
}
