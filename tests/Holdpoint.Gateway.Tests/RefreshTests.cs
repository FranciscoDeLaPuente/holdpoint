using System.Net;
using Xunit;
using static Holdpoint.Gateway.Tests.MutableMcpServer;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.3 (gateway y BD), criterios de aceptación: <c>POST /internal/servers/{id}/refresh</c>.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RefreshTests(PostgresFixture db)
{
    [Fact]
    public async Task AC1_una_herramienta_nueva_se_inserta_sin_tool_settings_y_va_en_added()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks", readOnly: true));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);

        mcp.Tools = [Tool("list_tasks", readOnly: true), Tool("delete_task", destructive: true)];
        var (added, retired, changed) = await Refresh.OkAsync(client, id);

        Assert.Equal(["delete_task"], added);
        Assert.Empty(retired);
        Assert.Empty(changed);
        Assert.Equal(1, await Refresh.ScalarAsync<long>(db,
            $"SELECT count(*) FROM tools WHERE servers_id = '{id}' AND name = 'delete_task' AND is_active AND derived_classification = 3"));
        Assert.Equal(0, await db.CountAsync("tool_settings"));
    }

    [Fact]
    public async Task AC2_una_herramienta_que_ya_no_se_ofrece_conserva_su_fila_retirada_y_va_en_retired()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks", readOnly: true), Tool("delete_task"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);

        mcp.Tools = [Tool("list_tasks", readOnly: true)];
        var (added, retired, changed) = await Refresh.OkAsync(client, id);

        Assert.Equal(["delete_task"], retired);
        Assert.Empty(added);
        Assert.Empty(changed);
        Assert.Equal(2, await db.CountAsync("tools"));
        Assert.Equal(1, await Refresh.ScalarAsync<long>(db,
            "SELECT count(*) FROM tools WHERE name = 'delete_task' AND NOT is_active AND retired_at IS NOT NULL"));
    }

    [Fact]
    public async Task AC3_una_retirada_con_ajustes_que_reaparece_recupera_su_fila_activa_con_sus_ajustes_y_va_en_added()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks", readOnly: true), Tool("delete_task"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var toolId = await Refresh.ScalarAsync<Guid>(db, "SELECT id FROM tools WHERE name = 'delete_task'");
        await db.ExecuteAsync(
            $"INSERT INTO tool_settings (tools_id, policy_override, updated_by) VALUES ('{toolId}', 2, 'admin')");
        mcp.Tools = [Tool("list_tasks", readOnly: true)];
        await Refresh.OkAsync(client, id);

        mcp.Tools = [Tool("list_tasks", readOnly: true), Tool("delete_task")];
        var (added, retired, changed) = await Refresh.OkAsync(client, id);

        Assert.Equal(["delete_task"], added);
        Assert.Empty(retired);
        Assert.Empty(changed);
        Assert.Equal(1, await Refresh.ScalarAsync<long>(db,
            $"SELECT count(*) FROM tools WHERE id = '{toolId}' AND name = 'delete_task' AND is_active AND retired_at IS NULL"));
        Assert.Equal(2, await db.CountAsync("tools"));
        Assert.Equal(1, await Refresh.ScalarAsync<long>(db,
            $"SELECT count(*) FROM tool_settings WHERE tools_id = '{toolId}' AND policy_override = 2"));
    }

    [Fact]
    public async Task AC4_si_cambian_las_anotaciones_se_recalcula_la_clasificacion_va_en_changed_y_tool_settings_no_cambia()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("edit_task", destructive: false));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        await db.ExecuteAsync(
            "INSERT INTO tool_settings (tools_id, classification_override, policy_override, updated_by) " +
            "SELECT id, 2, 1, 'admin' FROM tools");
        const string settingsSql = "SELECT s::text FROM tool_settings s";
        var settings = await Refresh.ScalarAsync<string>(db, settingsSql);

        mcp.Tools = [Tool("edit_task", destructive: true)];
        var (added, retired, changed) = await Refresh.OkAsync(client, id);

        Assert.Equal(["edit_task"], changed);
        Assert.Empty(added);
        Assert.Empty(retired);
        Assert.Equal((short)3, await Refresh.ScalarAsync<short>(db, "SELECT derived_classification FROM tools"));
        Assert.Equal(settings, await Refresh.ScalarAsync<string>(db, settingsSql));
    }

    [Fact]
    public async Task AC5_un_nombre_activo_en_otro_servidor_o_declare_goal_da_409_code_5_y_no_cambia_nada()
    {
        await db.ResetAsync();
        await using var other = await MutableMcpServer.StartAsync(Tool("search"));
        await using var mcp = await MutableMcpServer.StartAsync(Tool("list_tasks", readOnly: true), Tool("delete_task"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        await Refresh.RegisterAsync(client, "Otro", other);
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var before = await Refresh.SnapshotAsync(db);

        foreach (var forbidden in new[] { "search", "declare_goal" })
        {
            mcp.Tools = [Tool("list_tasks", destructive: true), Tool("new_task"), Tool(forbidden)];
            using var response = await Refresh.PostAsync(client, id);

            await Refresh.ProblemAsync(response, HttpStatusCode.Conflict, 5);
            Assert.Equal(before, await Refresh.SnapshotAsync(db));
        }
    }

    [Fact]
    public async Task AC6_si_no_responde_rechaza_la_credencial_o_empieza_a_pedirla_da_422_y_no_cambia_nada()
    {
        await db.ResetAsync();
        var credential = "prueba-" + Guid.NewGuid().ToString("N");
        await using var silent = await MutableMcpServer.StartAsync(Tool("silent_tool"));
        await using var rejecting = await MutableMcpServer.StartAsync(Tool("rejecting_tool"));
        rejecting.Token = credential;
        await using var demanding = await MutableMcpServer.StartAsync(Tool("demanding_tool"));
        await using var app = new GatewayFactory(db, connectTimeoutSeconds: 2);
        using var client = app.CreateInternalClient();
        var silentId = await Refresh.RegisterAsync(client, "Mudo", silent);
        var rejectingId = await Refresh.RegisterAsync(client, "Rechaza", rejecting, credential);
        var demandingId = await Refresh.RegisterAsync(client, "Pide", demanding);
        var before = await Refresh.SnapshotAsync(db);

        silent.Silent = true;
        rejecting.Token = "prueba-otra";
        demanding.Token = "prueba-nueva";
        foreach (var (id, code, reason) in new (Guid, int, int?)[]
        {
            (silentId, 2, 1), (rejectingId, 22, null), (demandingId, 22, null),
        })
        {
            using var response = await Refresh.PostAsync(client, id);

            await Refresh.ProblemAsync(response, HttpStatusCode.UnprocessableEntity, code, reason);
            Assert.Equal(before, await Refresh.SnapshotAsync(db));
        }
    }

    [Fact]
    public async Task AC7_tools_read_at_cambia_en_la_misma_transaccion_que_las_herramientas()
    {
        await db.ResetAsync();
        await using var mcp = await MutableMcpServer.StartAsync(Tool("edit_task", destructive: false), Tool("delete_task"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var id = await Refresh.RegisterAsync(client, "Gestor", mcp);
        var before = await Refresh.ReadAtAsync(db, id);

        mcp.Tools = [Tool("edit_task", destructive: true), Tool("new_task")];
        await Refresh.OkAsync(client, id);

        Assert.True(await Refresh.ReadAtAsync(db, id) > before, "tools_read_at no cambió");
        // xmin es la transacción que escribió cada fila: la del servidor y las tres herramientas es la misma.
        var serverTransaction = await Refresh.ScalarAsync<string>(db, "SELECT xmin::text FROM servers");
        Assert.Equal(3, await db.CountAsync("tools"));
        Assert.Equal(serverTransaction, await Refresh.ScalarAsync<string>(db,
            "SELECT string_agg(DISTINCT xmin::text, ',') FROM tools"));
    }
}
