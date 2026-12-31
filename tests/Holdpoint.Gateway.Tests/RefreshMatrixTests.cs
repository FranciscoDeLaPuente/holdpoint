using System.Net;
using Xunit;
using static Holdpoint.Gateway.Tests.MutableMcpServer;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.3 (gateway y BD), matriz de entradas y salidas.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RefreshMatrixTests(PostgresFixture db)
{
    private static string NewCredential() => "prueba-" + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Matriz_sin_credencial_da_200_y_ninguna_peticion_lleva_Authorization()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        lock (mcp.Requests) mcp.Requests.Clear();

        await Refresh.OkAsync(client, id);

        lock (mcp.Requests)
        {
            Assert.Contains(mcp.Requests, r => r.Method == "tools/list");
            Assert.All(mcp.Requests, r => Assert.Equal("", r.Authorization));
        }
    }

    [Fact]
    public async Task Matriz_con_credencial_el_Bearer_llega_al_servidor_y_no_sale_en_logs_ni_respuestas()
    {
        await db.ResetAsync();
        var credential = NewCredential();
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
            lock (mcp.Requests) mcp.Requests.Clear();

            using var response = await Refresh.PostAsync(client, id);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            responseText = await response.Content.ReadAsStringAsync();
        }
        finally
        {
            Console.SetOut(original);
        }

        lock (mcp.Requests)
        {
            Assert.Contains(mcp.Requests, r => r.Method == "tools/list");
            Assert.All(mcp.Requests, r => Assert.Equal("Bearer " + credential, r.Authorization));
        }
        Assert.DoesNotContain(credential, responseText);
        Assert.DoesNotContain(credential, Refresh.ReadLogs(stdout.ToString(), logDirectory));
    }

    [Fact]
    public async Task Matriz_una_credencial_que_no_se_puede_descifrar_da_422_code_22_sin_conectar_y_lo_dice_el_log()
    {
        await db.ResetAsync();
        var credential = NewCredential();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
        mcp.Token = credential;
        Guid id;
        await using (var first = new GatewayFactory(db))
        {
            using var client = first.CreateInternalClient();
            id = await Refresh.RegisterAsync(client, "Gestor", mcp, credential);
        }
        var before = await Refresh.SnapshotAsync(db);
        lock (mcp.Requests) mcp.Requests.Clear();

        var stdout = new StringWriter();
        var original = Console.Out;
        Console.SetOut(TextWriter.Synchronized(stdout));
        string logDirectory;
        try
        {
            // Otra fábrica genera otra HP_GATEWAY_CREDENTIAL_KEY.
            await using var app = new GatewayFactory(db);
            logDirectory = app.LogDirectory;
            using var client = app.CreateInternalClient();
            using var response = await Refresh.PostAsync(client, id);
            await Refresh.ProblemAsync(response, HttpStatusCode.UnprocessableEntity, 22);
        }
        finally
        {
            Console.SetOut(original);
        }

        lock (mcp.Requests) Assert.Empty(mcp.Requests);
        Assert.Equal(before, await Refresh.SnapshotAsync(db));
        var logs = Refresh.ReadLogs(stdout.ToString(), logDirectory);
        Assert.Contains("decrypt", logs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(credential, logs);
    }

    [Fact]
    public async Task Matriz_empieza_a_pedir_credencial_da_422_code_22_sin_reason_y_no_cambia_nada()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var before = await Refresh.SnapshotAsync(db);
        lock (mcp.Requests) mcp.Requests.Clear();

        mcp.Token = NewCredential();
        using var response = await Refresh.PostAsync(client, id);

        await Refresh.ProblemAsync(response, HttpStatusCode.UnprocessableEntity, 22);
        lock (mcp.Requests)
        {
            Assert.NotEmpty(mcp.Requests);
            Assert.All(mcp.Requests, r => Assert.Equal("", r.Authorization));
        }
        Assert.Equal(before, await Refresh.SnapshotAsync(db));
    }

    [Fact]
    public async Task Matriz_solo_cambia_la_descripcion_se_guarda_con_las_listas_vacias_y_tools_read_at_nuevo()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks", readOnly: true, description: "antes"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var before = await Refresh.ReadAtAsync(db, id);

        mcp.Tools = [Tool("list_tasks", readOnly: true, description: "después")];
        var (added, retired, changed) = await Refresh.OkAsync(client, id);

        Assert.Empty(added);
        Assert.Empty(retired);
        Assert.Empty(changed);
        Assert.Equal("después", await Refresh.ScalarAsync<string>(db, "SELECT description FROM tools"));
        Assert.True(await Refresh.ReadAtAsync(db, id) > before, "tools_read_at no cambió");
    }

    [Fact]
    public async Task Matriz_reaparece_con_otras_anotaciones_mismo_id_reclasificada_y_solo_en_added()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("old_task", readOnly: true));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var toolId = await Refresh.ScalarAsync<Guid>(db, "SELECT id FROM tools");
        await db.ExecuteAsync(
            $"INSERT INTO tool_settings (tools_id, policy_override, updated_by) VALUES ('{toolId}', 2, 'admin')");
        mcp.Tools = [];
        await Refresh.OkAsync(client, id);

        mcp.Tools = [Tool("old_task", destructive: true)];
        var (added, retired, changed) = await Refresh.OkAsync(client, id);

        Assert.Equal(["old_task"], added);
        Assert.Empty(retired);
        Assert.Empty(changed);
        Assert.Equal(1, await Refresh.ScalarAsync<long>(db,
            $"SELECT count(*) FROM tools WHERE id = '{toolId}' AND is_active AND derived_classification = 3"));
    }

    [Fact]
    public async Task Matriz_lista_vacia_retira_todas()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"), Tool("delete_task"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);

        mcp.Tools = [];
        var (added, retired, changed) = await Refresh.OkAsync(client, id);

        Assert.Equal(["delete_task", "list_tasks"], retired);
        Assert.Empty(added);
        Assert.Empty(changed);
        Assert.Equal("", await Refresh.ActiveNamesAsync(db));
        Assert.Equal(2, await db.CountAsync("tools"));
    }

    [Theory]
    [InlineData("caracter_nulo")]
    [InlineData("elemento_nulo")]
    public async Task Matriz_datos_que_no_se_pueden_guardar_o_lista_mal_formada_dan_422_code_3_reason_6_y_no_cambia_nada(string caso)
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var before = await Refresh.SnapshotAsync(db);

        mcp.Tools = caso == "caracter_nulo"
            ? [Tool("new_task", description: "a\0b")]
            : [Tool("new_task"), null];
        using var response = await Refresh.PostAsync(client, id);

        await Refresh.ProblemAsync(response, HttpStatusCode.UnprocessableEntity, 3, 6);
        Assert.Equal(before, await Refresh.SnapshotAsync(db));
    }

    [Fact]
    public async Task Matriz_nombre_repetido_en_la_lista_da_409_code_5_y_no_cambia_nada()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var before = await Refresh.SnapshotAsync(db);

        mcp.Tools = [Tool("new_task"), Tool("new_task")];
        using var response = await Refresh.PostAsync(client, id);

        await Refresh.ProblemAsync(response, HttpStatusCode.Conflict, 5);
        Assert.Equal(before, await Refresh.SnapshotAsync(db));
    }

    [Fact]
    public async Task Matriz_dos_relecturas_a_la_vez_dan_200_y_queda_la_lista_nueva()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);

        // Solo se retiene la primera lectura, que ya tiene la lista antigua.
        var firstHasRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;
        mcp.Tools = [Tool("old_list_task")];
        mcp.BeforeToolsReply = async () =>
        {
            if (Interlocked.Increment(ref reads) != 1) return;
            firstHasRead.SetResult();
            await release.Task;
        };

        var first = Refresh.PostAsync(client, id);
        // Si la primera acaba sin llegar a conectar, la prueba falla por su estado en vez de colgarse.
        await Task.WhenAny(firstHasRead.Task, first, Task.Delay(TimeSpan.FromSeconds(10)));
        mcp.Tools = [Tool("new_list_task")];
        var second = Refresh.PostAsync(client, id);
        // Sin serializar, la segunda acabaría ahora y la primera la pisaría después.
        await Task.WhenAny(second, Task.Delay(TimeSpan.FromSeconds(2)));
        release.SetResult();

        using var firstResponse = await first;
        using var secondResponse = await second;
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        Assert.Equal("new_list_task", await Refresh.ActiveNamesAsync(db));
    }

    [Fact]
    public async Task Matriz_un_id_desconocido_da_404_code_6()
    {
        await db.ResetAsync();
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await Refresh.PostAsync(client, Guid.CreateVersion7());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        await Refresh.ProblemAsync(response, HttpStatusCode.NotFound, 6);
    }
}
