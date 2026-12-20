using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Data.Migrations.Tests;

/// <summary>Filas de error de la matriz I/O de la historia 0.3, contra PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class MigratorMatrixTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private static async Task<long> CountAsync(string connectionString, string sql)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task Matrix_base_inaccesible_falla_sin_crear_roles()
    {
        var wrong = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Password = "prueba-" + Guid.NewGuid().ToString("N"),
            Pooling = false,
        }.ConnectionString;
        var variables = new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = "prueba-" + Guid.NewGuid().ToString("N"),
            ["HP_BFF_DB_PASSWORD"] = "prueba-" + Guid.NewGuid().ToString("N"),
        };

        Assert.ThrowsAny<Exception>(() => Migrator.Run(wrong, variables));

        var roles = await CountAsync(_postgres.GetConnectionString(),
            "SELECT count(*) FROM pg_roles WHERE rolname IN ('hp_gateway', 'hp_bff')");
        Assert.Equal(0, roles);
    }

    [Fact]
    public async Task Matrix_falta_contrasena_de_rol_falla_nombrando_la_variable_sin_crear_nada()
    {
        var variables = new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = "",
            ["HP_BFF_DB_PASSWORD"] = "prueba-" + Guid.NewGuid().ToString("N"),
        };

        var ex = Assert.ThrowsAny<Exception>(() => Migrator.Run(_postgres.GetConnectionString(), variables));
        Assert.Contains("HP_GATEWAY_DB_PASSWORD", ex.Message);

        var cs = _postgres.GetConnectionString();
        Assert.Equal(0, await CountAsync(cs, "SELECT count(*) FROM pg_roles WHERE rolname IN ('hp_gateway', 'hp_bff')"));
        Assert.Equal(0, await CountAsync(cs, "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'schema_versions'"));
    }
}
