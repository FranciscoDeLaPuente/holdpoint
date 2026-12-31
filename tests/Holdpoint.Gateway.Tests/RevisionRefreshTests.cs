using System.Net;
using Npgsql;
using Xunit;
using static Holdpoint.Gateway.Tests.MutableMcpServer;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.3 (gateway y BD): huecos de pruebas que encontró la revisión.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RevisionRefreshTests(PostgresFixture db)
{
    private const string BusyGateway =
        "SELECT count(*) FROM pg_stat_activity WHERE usename = 'hp_gateway' AND state <> 'idle'";

    private const string BlockedGateway =
        "SELECT count(*) FROM pg_stat_activity WHERE usename = 'hp_gateway' AND wait_event_type = 'Lock'";

    private async Task WaitForAsync(string countSql, bool expectRows, string failure)
    {
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (await Refresh.ScalarAsync<long>(db, countSql) > 0 != expectRows)
        {
            Assert.True(DateTime.UtcNow < limit, failure);
            await Task.Delay(20);
        }
    }

    [Fact]
    public async Task Revision_una_segunda_relectura_igual_no_vuelve_a_retirar_ni_cambia_retired_at()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"), Tool("delete_task"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        mcp.Tools = [Tool("list_tasks")];
        await Refresh.OkAsync(client, id);
        const string retiredAtSql = "SELECT retired_at FROM tools WHERE name = 'delete_task'";
        var retiredAt = await Refresh.ScalarAsync<DateTime>(db, retiredAtSql);

        var (added, retired, changed) = await Refresh.OkAsync(client, id);

        Assert.Empty(added);
        Assert.Empty(retired);
        Assert.Empty(changed);
        Assert.Equal(retiredAt, await Refresh.ScalarAsync<DateTime>(db, retiredAtSql));
    }

    [Fact]
    public async Task Revision_un_nombre_retirado_en_un_servidor_lo_puede_ofrecer_otro_y_va_en_added()
    {
        await db.ResetAsync();
        await using var first = await MutableMcpServer.StartAsync(Tool("list_tasks"), Tool("search"));
        await using var second = await MutableMcpServer.StartAsync(Tool("other_tool"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var firstId = await Refresh.RegisterAsync(client, "A", first);
        var secondId = await Refresh.RegisterAsync(client, "B", second);
        first.Tools = [Tool("list_tasks")];
        await Refresh.OkAsync(client, firstId);

        second.Tools = [Tool("other_tool"), Tool("search")];
        var (added, _, _) = await Refresh.OkAsync(client, secondId);

        Assert.Equal(["search"], added);
        Assert.Equal(1, await Refresh.ScalarAsync<long>(db,
            $"SELECT count(*) FROM tools WHERE name = 'search' AND is_active AND servers_id = '{secondId}'"));
    }

    [Fact]
    public async Task Revision_otro_inputSchema_y_otras_anotaciones_se_guardan_en_tools()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("edit_task", destructive: false));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);

        mcp.Tools =
        [
            new
            {
                name = "edit_task",
                description = "d",
                inputSchema = new { type = "object", properties = new { title = new { type = "string" } } },
                annotations = new { destructiveHint = true },
            },
        ];
        await Refresh.OkAsync(client, id);

        Assert.Equal("string", await Refresh.ScalarAsync<string>(db,
            "SELECT input_schema #>> '{properties,title,type}' FROM tools"));
        Assert.Equal("true", await Refresh.ScalarAsync<string>(db, "SELECT annotations ->> 'destructiveHint' FROM tools"));
    }

    [Fact]
    public async Task Revision_si_el_cliente_cancela_no_cambia_nada_y_la_siguiente_relectura_funciona()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var before = await Refresh.SnapshotAsync(db);

        var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        mcp.Tools = [Tool("new_task")];
        mcp.BeforeToolsReply = async () =>
        {
            reading.TrySetResult();
            await release.Task;
        };
        using var cancellation = new CancellationTokenSource();
        var refresh = client.PostAsync($"/internal/servers/{id}/refresh", null, cancellation.Token);
        await reading.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        // Con la lista todavía retenida, se da tiempo a que la gateway abandone. No se exige aquí: lo que
        // importa es que, al soltarla, no se guarde nada. El cliente en memoria no vuelve hasta que la
        // gateway acaba, así que la petición se espera después de soltar.
        var limit = DateTime.UtcNow.AddSeconds(3);
        while (await Refresh.ScalarAsync<long>(db, BusyGateway) > 0 && DateTime.UtcNow < limit)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
        release.SetResult();

        // La gateway ha terminado con la petición cuando ya no tiene ninguna transacción abierta.
        await WaitForAsync(BusyGateway, false, "la relectura cancelada sigue abierta");
        Assert.Equal(before, await Refresh.SnapshotAsync(db));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await refresh);

        mcp.BeforeToolsReply = null;
        var (added, retired, _) = await Refresh.OkAsync(client, id);
        Assert.Equal(["new_task"], added);
        Assert.Equal(["list_tasks"], retired);
    }

    [Fact]
    public async Task Revision_un_interbloqueo_con_otra_transaccion_da_409_code_5_y_no_cambia_nada()
    {
        await db.ResetAsync();
        // La víctima es quien comprueba antes el interbloqueo: la gateway, a los 3 s; la prueba, a los 60.
        await db.ExecuteAsync("ALTER ROLE hp_gateway SET deadlock_timeout = '3s'");
        try
        {
            await using var other = await MutableMcpServer.StartAsync(Tool("search"));
            await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
            await using var app = new GatewayFactory(db);
            using var client = app.CreateInternalClient();
            var otherId = await Refresh.RegisterAsync(client, "Otro", other);
            var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
            var before = await Refresh.SnapshotAsync(db);

            await using var writer = new NpgsqlConnection(db.AdminConnectionString);
            await writer.OpenAsync(TestContext.Current.CancellationToken);
            await using var transaction = await writer.BeginTransactionAsync(TestContext.Current.CancellationToken);
            async Task WriteAsync(string sql)
            {
                await using var command = new NpgsqlCommand(sql, writer, transaction);
                await command.ExecuteNonQueryAsync();
            }
            string Insert(string name) =>
                "INSERT INTO tools (id, servers_id, name, input_schema, derived_classification) " +
                $"VALUES ('{Guid.CreateVersion7()}', '{otherId}', '{name}', '{{}}'::jsonb, 4)";

            await WriteAsync("SET LOCAL deadlock_timeout = '60s'");
            await WriteAsync(Insert("beta"));
            // La gateway escribe por nombre: inserta alpha y se queda esperando en beta.
            mcp.Tools = [Tool("alpha"), Tool("beta")];
            var refresh = Refresh.PostAsync(client, id);
            await WaitForAsync(BlockedGateway, true, "la relectura no llegó a esperar a la otra transacción");
            await WriteAsync(Insert("alpha"));
            await transaction.RollbackAsync(TestContext.Current.CancellationToken);

            using var response = await refresh;
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            await Refresh.ProblemAsync(response, HttpStatusCode.Conflict, 5);
            Assert.Equal(before, await Refresh.SnapshotAsync(db));
        }
        finally
        {
            await db.ExecuteAsync("ALTER ROLE hp_gateway RESET deadlock_timeout");
        }
    }

    [Fact]
    public async Task Revision_una_credencial_rechazada_no_sale_en_la_respuesta_ni_en_los_logs()
    {
        await db.ResetAsync();
        var credential = "prueba-" + Guid.NewGuid().ToString("N");
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
        mcp.Token = credential;

        var stdout = new StringWriter();
        var original = Console.Out;
        Console.SetOut(TextWriter.Synchronized(stdout));
        string responseText, logDirectory;
        try
        {
            await using var app = new GatewayFactory(db);
            logDirectory = app.LogDirectory;
            using var client = app.CreateInternalClient();
            var id = await Refresh.RegisterAsync(client, "Gestor", mcp, credential);
            mcp.Token = "prueba-otra";
            lock (mcp.Requests) mcp.Requests.Clear();

            using var response = await Refresh.PostAsync(client, id);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            responseText = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            Console.SetOut(original);
        }

        lock (mcp.Requests) Assert.Contains(mcp.Requests, r => r.Authorization == "Bearer " + credential);
        Assert.DoesNotContain(credential, responseText);
        Assert.DoesNotContain(credential, Refresh.ReadLogs(stdout.ToString(), logDirectory));
    }
}
