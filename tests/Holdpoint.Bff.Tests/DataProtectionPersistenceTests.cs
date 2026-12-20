using System.Net;
using Holdpoint.Data.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 0.5, AC-5: las claves de la cookie sobreviven a un reinicio del bff (PostgreSQL 18 real).</summary>
[Trait("Category", "Integration")]
public sealed class DataProtectionPersistenceTests : IAsyncLifetime
{
    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task AC5_la_cookie_sigue_valiendo_tras_reiniciar_el_bff_porque_las_claves_estan_en_postgresql()
    {
        Migrator.Run(_postgres.GetConnectionString(), new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
            ["HP_BFF_DB_PASSWORD"] = BffPassword,
        });

        var admin = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString());
        var database = new BffDatabase(
            $"{_postgres.Hostname}:{_postgres.GetMappedPublicPort(5432)}", admin.Database!, BffPassword);
        var password = "prueba-" + Guid.NewGuid().ToString("N");

        string cookie;
        await using (var first = new BffFactory(database, password))
        {
            using var client = first.CreateApiClient();
            using var login = await Api.LoginAsync(client, BffFactory.AllRolesUser, password);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            cookie = Api.SessionCookie(login);
        }

        await using (var conn = new NpgsqlConnection(admin.ConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand("SELECT count(*) FROM data_protection_keys", conn);
            Assert.True((long)(await cmd.ExecuteScalarAsync())! > 0, "no hay claves en data_protection_keys");
        }

        // Reinicio: una instancia nueva del bff, con las mismas variables y la misma base.
        await using var second = new BffFactory(database, password);
        using var client2 = second.CreateApiClient();
        using var me = await client2.SendAsync(Api.WithCookie(HttpMethod.Get, "/api/auth/me", cookie));

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(BffFactory.AllRolesUser, (await Api.JsonAsync(me)).GetProperty("username").GetString());
    }
}
