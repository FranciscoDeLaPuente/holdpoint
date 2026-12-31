using System.Net;
using Npgsql;
using Xunit;
using static Holdpoint.Gateway.Tests.MutableMcpServer;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.3: carrera entre servidores por el mismo nombre de herramienta.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RefreshRaceTests(PostgresFixture db)
{
    [Fact]
    public async Task Regla_perder_la_carrera_por_un_nombre_con_otro_servidor_da_409_code_5_y_no_cambia_nada()
    {
        await db.ResetAsync();
        await using var other = await MutableMcpServer.StartAsync(Tool("search"));
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var otherId = await Refresh.RegisterAsync(client, "Otro", other);
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var snapshot =
            $"SELECT concat_ws(E'\\n', (SELECT s::text FROM servers s WHERE s.id = '{id}'), " +
            $"(SELECT string_agg(t::text, E'\\n' ORDER BY t.id) FROM tools t WHERE t.servers_id = '{id}'))";
        var before = await Refresh.ScalarAsync<string>(db, snapshot);

        // Sin confirmar, la relectura no ve la fila, pero su INSERT del mismo nombre espera al índice único.
        await using var writer = new NpgsqlConnection(db.AdminConnectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await using (var insert = new NpgsqlCommand(
            "INSERT INTO tools (id, servers_id, name, input_schema, derived_classification) " +
            $"VALUES ('{Guid.CreateVersion7()}', '{otherId}', 'contested', '{{}}'::jsonb, 4)", writer, transaction))
        {
            await insert.ExecuteNonQueryAsync();
        }

        mcp.Tools = [Tool("contested")];
        var refresh = Refresh.PostAsync(client, id);
        var blocked = false;
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (!blocked && !refresh.IsCompleted && DateTime.UtcNow < limit)
        {
            blocked = await Refresh.ScalarAsync<long>(db,
                "SELECT count(*) FROM pg_stat_activity WHERE usename = 'hp_gateway' AND wait_event_type = 'Lock'") > 0;
            if (!blocked) await Task.Delay(50);
        }
        await transaction.CommitAsync();

        using var response = await refresh;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await Refresh.ProblemAsync(response, HttpStatusCode.Conflict, 5);
        Assert.True(blocked, "la relectura no llegó a esperar a la otra transacción");
        Assert.Equal(before, await Refresh.ScalarAsync<string>(db, snapshot));
    }
}
