using Xunit;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Holdpoint.Data.Migrations.Tests;

/// <summary>Pruebas de integración de la historia 0.3 (AC-2 y AC-3) contra PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class MigratorTests : IAsyncLifetime
{
    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    private static readonly IReadOnlyDictionary<string, string> Variables = new Dictionary<string, string>
    {
        ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
        ["HP_BFF_DB_PASSWORD"] = BffPassword,
    };

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }

    private string ConnectionStringFor(string user, string password)
        => new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Username = user,
            Password = password,
            Pooling = false,
        }.ConnectionString;

    [Fact]
    public async Task AC_2_la_primera_migracion_crea_los_roles_que_se_conectan_y_sin_contrasenas_en_db()
    {
        Migrator.Run(_postgres.GetConnectionString(), Variables);

        var roles = await ScalarAsync<long>(_postgres.GetConnectionString(),
            "SELECT count(*) FROM pg_roles WHERE rolname IN ('hp_gateway', 'hp_bff')");
        Assert.Equal(2, roles);

        Assert.Equal(1, await ScalarAsync<int>(ConnectionStringFor("hp_gateway", GatewayPassword), "SELECT 1"));
        Assert.Equal(1, await ScalarAsync<int>(ConnectionStringFor("hp_bff", BffPassword), "SELECT 1"));

        var dbDir = Path.Combine(RepoRoot.Find(), "db");
        Assert.True(Directory.Exists(dbDir), "no existe la carpeta db/");
        foreach (var file in Directory.EnumerateFiles(dbDir, "*", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain(GatewayPassword, text);
            Assert.DoesNotContain(BffPassword, text);
        }
    }

    [Fact]
    public async Task AC_3_una_segunda_ejecucion_no_aplica_nada_y_schema_versions_no_duplica()
    {
        var first = Migrator.Run(_postgres.GetConnectionString(), Variables);
        Assert.NotEmpty(first);

        var second = Migrator.Run(_postgres.GetConnectionString(), Variables);
        Assert.Empty(second);

        var files = Directory.EnumerateFiles(Path.Combine(RepoRoot.Find(), "db", "migrations"), "V*.sql").Count();
        Assert.True(files > 0, "no hay migraciones en db/migrations/");

        var total = await ScalarAsync<long>(_postgres.GetConnectionString(), "SELECT count(*) FROM public.schema_versions");
        var distinct = await ScalarAsync<long>(_postgres.GetConnectionString(), "SELECT count(DISTINCT scriptname) FROM public.schema_versions");
        Assert.Equal(files, total);
        Assert.Equal(files, distinct);
    }
}
