using DbUp;
using DbUp.Engine;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Data.Migrations.Tests;

/// <summary>#96 (spec 96), C-3 y C-4: la migración que hace opcional la credencial, contra PostgreSQL 18 real.</summary>
[Trait("Category", "Integration")]
public sealed class OptionalCredentialMigrationTests : IAsyncLifetime
{
    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");

    private static readonly Dictionary<string, string> Variables = new()
    {
        ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
        ["HP_BFF_DB_PASSWORD"] = BffPassword,
    };

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    private string Admin => _postgres.GetConnectionString();
    private string Gateway => ConnectionStringFor("hp_gateway", GatewayPassword);
    private string Bff => ConnectionStringFor("hp_bff", BffPassword);

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private string ConnectionStringFor(string user, string password)
        => new NpgsqlConnectionStringBuilder(Admin) { Username = user, Password = password, Pooling = false }.ConnectionString;

    /// <summary>
    /// Deja la base como antes de #96. El Migrator no admite parar en una versión, así que se aplican con DbUp
    /// los ficheros V001 a V003, con el mismo nombre y el mismo diario: después el Migrator solo aplica el resto.
    /// </summary>
    private void MigrateUpToV003()
    {
        var scripts = Directory.EnumerateFiles(Path.Combine(RepoRoot.Find(), "db", "migrations"), "V*.sql")
            .Select(path => (Name: Path.GetFileName(path), path))
            .Where(f => string.CompareOrdinal(f.Name, "V004") < 0)
            .OrderBy(f => f.Name, StringComparer.Ordinal)
            .Select(f => new SqlScript(f.Name, File.ReadAllText(f.path)))
            .ToArray();
        Assert.Equal(3, scripts.Length);

        var result = DeployChanges.To
            .PostgresqlDatabase(Admin)
            .WithScripts(scripts)
            .WithVariables(Variables)
            .WithTransactionPerScript()
            .JournalToPostgresqlTable("public", "schema_versions")
            .Build()
            .PerformUpgrade();
        Assert.True(result.Successful, result.Error?.Message);
    }

    private void Migrate() => Migrator.Run(Admin, Variables);

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }

    private static string Insert(string name, string credential) =>
        "INSERT INTO servers (id, name, url, credential_encrypted, tools_read_at) " +
        $"VALUES (gen_random_uuid(), '{name}', 'http://servidor/mcp', {credential}, clock_timestamp())";

    [Fact]
    public async Task C4_un_servidor_registrado_antes_conserva_su_credencial_y_queda_con_has_credential_true()
    {
        MigrateUpToV003();
        await ExecuteAsync(Gateway, Insert("antiguo", "'\\x0102ff'::bytea"));

        Migrate();

        Assert.Equal("0102ff", await ScalarAsync<string>(Admin,
            "SELECT encode(credential_encrypted, 'hex') FROM servers WHERE name = 'antiguo'"));
        Assert.True(await ScalarAsync<bool>(Admin, "SELECT has_credential FROM servers WHERE name = 'antiguo'"));
    }

    [Fact]
    public async Task C3_hp_gateway_puede_guardar_un_servidor_sin_credencial_y_queda_con_has_credential_false()
    {
        MigrateUpToV003();
        Migrate();

        await ExecuteAsync(Gateway, Insert("sin", "NULL"));
        await ExecuteAsync(Gateway, Insert("con", "'\\x01'::bytea"));

        Assert.False(await ScalarAsync<bool>(Admin, "SELECT has_credential FROM servers WHERE name = 'sin'"));
        Assert.True(await ScalarAsync<bool>(Admin, "SELECT has_credential FROM servers WHERE name = 'con'"));
    }

    [Fact]
    public async Task C3_hp_bff_lee_has_credential()
    {
        Migrate();
        await ExecuteAsync(Gateway, Insert("con", "'\\x01'::bytea"));

        Assert.True(await ScalarAsync<bool>(Bff, "SELECT has_credential FROM servers"));
    }

    [Fact]
    public async Task C3_hp_bff_sigue_sin_poder_leer_credential_encrypted()
    {
        Migrate();

        var ex = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecuteAsync(Bff, "SELECT credential_encrypted FROM servers"));

        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("hp_gateway")]
    public async Task C3_has_credential_no_se_puede_escribir_al_insertar(string role)
    {
        Migrate();

        var ex = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            role == "admin" ? Admin : Gateway,
            "INSERT INTO servers (id, name, url, has_credential, tools_read_at) " +
            "VALUES (gen_random_uuid(), 'x', 'http://servidor/mcp', true, clock_timestamp())"));

        // 428C9: columna generada, que solo admite DEFAULT.
        Assert.Equal("428C9", ex.SqlState);
    }

    // PostgreSQL rechaza la escritura de una columna generada (428C9) antes de mirar los permisos del rol.
    [Theory]
    [InlineData("admin")]
    [InlineData("hp_gateway")]
    [InlineData("hp_bff")]
    public async Task C3_has_credential_no_se_puede_actualizar(string role)
    {
        Migrate();
        await ExecuteAsync(Gateway, Insert("con", "'\\x01'::bytea"));
        var connection = role switch { "admin" => Admin, "hp_gateway" => Gateway, _ => Bff };

        var ex = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecuteAsync(connection, "UPDATE servers SET has_credential = false"));

        Assert.Equal("428C9", ex.SqlState);
    }
}
