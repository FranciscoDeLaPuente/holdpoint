using Npgsql;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.1, puntos 3 y 4 de la revisión: valores por defecto y CHECK del esquema (conexión de administrador).</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SchemaReviewTests(PostgresFixture db)
{
    private async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(db.AdminConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    private static async Task ExecAsync(NpgsqlConnection conn, string sql, params (string, object)[] parameters)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (name, value) in parameters) cmd.Parameters.AddWithValue(name, value);
        await cmd.ExecuteNonQueryAsync();
    }

    private const string InsertServer =
        "INSERT INTO servers (id, name, url, credential_encrypted, tools_read_at) VALUES (@id, @name, @url, '\\x01', clock_timestamp())";

    [Fact]
    public async Task Revision_3_un_insert_en_tools_sin_is_active_deja_is_active_a_true()
    {
        await db.ResetAsync();
        await using var conn = await OpenAsync();
        var serverId = Guid.NewGuid();
        await ExecAsync(conn, InsertServer, ("id", serverId), ("name", "S"), ("url", "http://127.0.0.1/mcp"));
        await ExecAsync(conn,
            "INSERT INTO tools (id, servers_id, name, input_schema, derived_classification) VALUES (@id, @s, 't', '{}'::jsonb, 4)",
            ("id", Guid.NewGuid()), ("s", serverId));

        await using var cmd = new NpgsqlCommand("SELECT is_active FROM tools WHERE name = 't'", conn);
        Assert.Equal(true, await cmd.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Revision_4_un_name_de_101_caracteres_o_un_url_de_2049_violan_un_check()
    {
        await db.ResetAsync();
        await using var conn = await OpenAsync();

        var longName = await Assert.ThrowsAsync<PostgresException>(() => ExecAsync(conn, InsertServer,
            ("id", Guid.NewGuid()), ("name", new string('a', 101)), ("url", "http://127.0.0.1/mcp")));
        Assert.Equal("23514", longName.SqlState);

        var longUrl = await Assert.ThrowsAsync<PostgresException>(() => ExecAsync(conn, InsertServer,
            ("id", Guid.NewGuid()), ("name", "S"), ("url", "http://127.0.0.1/" + new string('a', 2049 - "http://127.0.0.1/".Length))));
        Assert.Equal("23514", longUrl.SqlState);
    }
}
