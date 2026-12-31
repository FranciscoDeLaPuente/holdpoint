using Holdpoint.Gateway.Adapters;
using Npgsql;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.1, AC-18: las pruebas de los repositorios llevan Category=Integration y usan PostgreSQL 18 de Testcontainers.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ServerRepositoryTests(PostgresFixture db)
{
    [Fact]
    public async Task AC18_el_repositorio_se_prueba_con_postgresql_18_de_testcontainers_y_la_clase_lleva_category_integration()
    {
        await db.ResetAsync();

        // La propia clase lleva el rasgo Integration y la imagen es PostgreSQL 18.
        var traits = typeof(ServerRepositoryTests).GetCustomAttributes(typeof(TraitAttribute), inherit: false)
            .Cast<TraitAttribute>();
        Assert.Contains(traits, t => t.Name == "Category" && t.Value == "Integration");
        Assert.Equal("postgres:18", PostgresFixture.Image);

        // El repositorio funciona contra la base real, con el rol hp_gateway.
        await using var dataSource = NpgsqlDataSource.Create(db.RoleConnectionString("hp_gateway", db.GatewayPassword));
        await using (var conn = await dataSource.OpenConnectionAsync())
        await using (var cmd = new NpgsqlCommand("SHOW server_version_num", conn))
        {
            Assert.StartsWith("18", (string)(await cmd.ExecuteScalarAsync())!);
        }
        var repository = new ServerRepository(dataSource, SqlCatalog.LoadEmbedded());
        Assert.False(await repository.ServerNameExistsAsync("Gestor de tareas"));
    }
}
