using System.Net;
using System.Text;
using System.Text.Json;
using Holdpoint.Gateway.Adapters;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;
using Npgsql;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.1, puntos de la revisión sobre el alta en la gateway.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegistrationReviewTests(PostgresFixture db)
{
    private static string NewCredential() => "prueba-" + Guid.NewGuid().ToString("N");

    private static void AssertInvalidRequest(JsonElement body) =>
        Assert.Equal(19, body.GetProperty("code").GetInt32());

    private async Task<string?> ScalarAsync(string sql)
    {
        await using var conn = new NpgsqlConnection(db.AdminConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        var value = await cmd.ExecuteScalarAsync();
        return value is null or DBNull ? null : Convert.ToString(value);
    }

    [Fact]
    public async Task Revision_2_text_plain_o_sin_content_type_da_400_code_19_nunca_500()
    {
        await db.ResetAsync();
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var json = JsonSerializer.Serialize(new { name = "Servidor", url = "http://127.0.0.1:1/mcp", credential = NewCredential() });

        using var plain = await client.PostAsync("/internal/servers", new StringContent(json, Encoding.UTF8, "text/plain"));
        Assert.Equal(HttpStatusCode.BadRequest, plain.StatusCode);
        AssertInvalidRequest(await GatewayFactory.JsonAsync(plain));

        using var sinTipo = new HttpRequestMessage(HttpMethod.Post, "/internal/servers")
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(json)),
        };
        sinTipo.Content.Headers.ContentType = null;
        using var none = await client.SendAsync(sinTipo);
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        AssertInvalidRequest(await GatewayFactory.JsonAsync(none));
    }

    [Fact]
    public async Task Revision_5_los_espacios_alrededor_no_evaden_el_nombre_repetido_ni_vacian_la_credencial_y_se_recortan_al_guardar()
    {
        await db.ResetAsync();
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        await using var first = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        using var ok = await GatewayFactory.RegisterAsync(client, "Gestor de tareas", first.Url.ToString(), NewCredential());
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        // Nombre repetido con espacios delante y detrás.
        await using var other = await FakeMcpServer.StartAsync(tools: [new FakeTool("otra")]);
        using var taken = await GatewayFactory.RegisterAsync(client, " Gestor de tareas ", other.Url.ToString(), NewCredential());
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal(4, (await GatewayFactory.JsonAsync(taken)).GetProperty("code").GetInt32());

        // Credencial solo con espacios.
        using var blank = await GatewayFactory.RegisterAsync(client, "Otro", other.Url.ToString(), "   ");
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        AssertInvalidRequest(await GatewayFactory.JsonAsync(blank));

        // Alta correcta con espacios alrededor del nombre y de la URL: se guardan recortados.
        using var padded = await GatewayFactory.RegisterAsync(
            client, "  Nombre con espacios  ", "  " + other.Url + "  ", NewCredential());
        Assert.Equal(HttpStatusCode.Created, padded.StatusCode);
        Assert.Equal("Nombre con espacios", await ScalarAsync("SELECT name FROM servers WHERE name = 'Nombre con espacios'"));
        Assert.Equal(other.Url.ToString(), await ScalarAsync("SELECT url FROM servers WHERE name = 'Nombre con espacios'"));
    }

    [Fact]
    public async Task Revision_6_url_con_usuario_y_clave_da_400_code_19_sin_conectar_ni_guardar()
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var url = $"http://usuario:clave@127.0.0.1:{fake.Url.Port}/mcp";

        using var response = await GatewayFactory.RegisterAsync(client, "Servidor", url, NewCredential());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertInvalidRequest(await GatewayFactory.JsonAsync(response));
        lock (fake.Requests) Assert.Empty(fake.Requests);
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }

    [Theory]
    [InlineData("salto_de_linea", "\n")]
    [InlineData("caracter_de_control", "\u0001")]
    [InlineData("no_ascii", "ñ")]
    public async Task Revision_15_credencial_con_caracteres_no_validos_da_400_code_19_sin_conectar_y_sin_rastro_en_respuesta_ni_logs(
        string caso, string extra)
    {
        Assert.NotEmpty(caso);
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        var marca = Guid.NewGuid().ToString("N");
        var credential = "prueba-" + marca + extra + "fin";

        var stdout = new StringWriter();
        var original = Console.Out;
        Console.SetOut(TextWriter.Synchronized(stdout));
        string responseText, logDirectory;
        HttpStatusCode status;
        try
        {
            await using var app = new GatewayFactory(db);
            logDirectory = app.LogDirectory;
            using var client = app.CreateInternalClient();
            using var response = await GatewayFactory.RegisterAsync(client, "Servidor", fake.Url.ToString(), credential);
            status = response.StatusCode;
            responseText = await response.Content.ReadAsStringAsync();
        }
        finally
        {
            Console.SetOut(original);
        }

        Assert.Equal(HttpStatusCode.BadRequest, status);
        AssertInvalidRequest(JsonDocument.Parse(responseText).RootElement);
        lock (fake.Requests) Assert.Empty(fake.Requests);
        Assert.Equal(0, await db.CountAsync("servers"));

        var logs = new StringBuilder(stdout.ToString());
        foreach (var file in Directory.EnumerateFiles(logDirectory))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            logs.Append(new StreamReader(stream).ReadToEnd());
        }
        Assert.DoesNotContain(marca, responseText);
        Assert.DoesNotContain(marca, logs.ToString());
    }

    [Fact]
    public async Task Revision_8_nombre_repetido_con_otras_mayusculas_o_tildes_da_409_code_4_sin_contactar_con_el_servidor_nuevo()
    {
        await db.ResetAsync();
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        await using var first = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        using var ok = await GatewayFactory.RegisterAsync(client, "Gestor de tareas", first.Url.ToString(), NewCredential());
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        foreach (var name in new[] { "GESTOR DE TAREAS", "Géstor de tàreas" })
        {
            await using var fresh = await FakeMcpServer.StartAsync(tools: [new FakeTool("otra_" + Guid.NewGuid().ToString("N"))]);
            using var response = await GatewayFactory.RegisterAsync(client, name, fresh.Url.ToString(), NewCredential());
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal(4, (await GatewayFactory.JsonAsync(response)).GetProperty("code").GetInt32());
            lock (fresh.Requests) Assert.Empty(fresh.Requests);
        }
    }

    [Fact]
    public async Task Revision_24_insert_async_devuelve_ServerNameTaken_y_ToolConflict_como_resultado_sin_lanzar()
    {
        await db.ResetAsync();
        await using var dataSource = NpgsqlDataSource.Create(db.RoleConnectionString("hp_gateway", db.GatewayPassword));
        var repository = new ServerRepository(dataSource, SqlCatalog.LoadEmbedded());
        const string schema = """{"type":"object"}""";
        byte[] credential = [1, 2, 3];

        var created = await repository.InsertAsync(Guid.CreateVersion7(), "Gestor de tareas", "http://127.0.0.1:1/mcp", credential,
            [new NewTool("list_tasks", "d", schema, null, 1)]);
        Assert.Equal(InsertOutcome.Created, created);

        // Nombre repetido sin distinguir mayúsculas.
        var nameTaken = await repository.InsertAsync(Guid.CreateVersion7(), "gestor de TAREAS", "http://127.0.0.1:2/mcp", credential,
            [new NewTool("otra", null, schema, null, 4)]);
        Assert.Equal(InsertOutcome.ServerNameTaken, nameTaken);
        Assert.Equal(1, await db.CountAsync("servers"));

        // Herramienta ya activa en otro servidor: resultado, no excepción. Solo cubre la rama que se ve
        // sin arnés de concurrencia (la violación de tools_name_active_key en carrera no se provoca aquí).
        var toolConflict = await repository.InsertAsync(Guid.CreateVersion7(), "Otro servidor", "http://127.0.0.1:3/mcp", credential,
            [new NewTool("list_tasks", null, schema, null, 4)]);
        Assert.Equal(InsertOutcome.ToolConflict, toolConflict);
        Assert.Equal(1, await db.CountAsync("servers"));
        Assert.Equal(1, await db.CountAsync("tools"));
    }

    [Fact]
    public async Task Revision_25_el_alta_guarda_descripcion_esquema_y_anotaciones_tal_como_las_declara_el_servidor()
    {
        await db.ResetAsync();

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddMcpServer()
            .WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools([
                McpServerTool.Create((Func<string>)(() => "ok"),
                    new McpServerToolCreateOptions { Name = "con_anotacion", Description = "Lista cosas.", ReadOnly = true }),
                McpServerTool.Create((Func<string>)(() => "ok"),
                    new McpServerToolCreateOptions { Name = "sin_anotacion" }),
            ]);
        await using var server = builder.Build();
        server.MapMcp("/mcp");
        await server.StartAsync();
        var url = new Uri(new Uri(server.Urls.First()), "/mcp");

        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        using var response = await GatewayFactory.RegisterAsync(client, "Servidor", url.ToString(), NewCredential());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        Assert.Equal("Lista cosas.", await ScalarAsync("SELECT description FROM tools WHERE name = 'con_anotacion'"));
        Assert.Equal("object", await ScalarAsync("SELECT input_schema->>'type' FROM tools WHERE name = 'con_anotacion'"));
        Assert.Equal("true", await ScalarAsync("SELECT annotations->>'readOnlyHint' FROM tools WHERE name = 'con_anotacion'"));
        Assert.Equal("1", await ScalarAsync("SELECT count(*) FROM tools WHERE name = 'sin_anotacion' AND annotations IS NULL"));
        await server.StopAsync();
    }
}
