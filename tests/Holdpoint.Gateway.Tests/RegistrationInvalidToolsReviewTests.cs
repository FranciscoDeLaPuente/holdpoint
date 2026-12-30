using System.Net;
using System.Text;
using System.Text.Json;
using Holdpoint.Gateway.Adapters;
using Npgsql;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Issue #92, puntos de la revisión.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegistrationInvalidToolsReviewTests(PostgresFixture db)
{
    [Fact]
    public async Task Revision92_datos_no_validos_del_servidor_lanzan_22021_y_no_se_achacan_a_las_herramientas()
    {
        await db.ResetAsync();
        await using var dataSource = NpgsqlDataSource.Create(db.RoleConnectionString("hp_gateway", db.GatewayPassword));
        var repository = new ServerRepository(dataSource, SqlCatalog.LoadEmbedded());

        var exception = await Assert.ThrowsAsync<PostgresException>(() => repository.InsertAsync(
            Guid.CreateVersion7(), "a\0", "http://127.0.0.1:1/mcp", [1, 2, 3],
            [new NewTool("valida", "d", """{"type":"object"}""", null, 1)]));

        Assert.Equal("22021", exception.SqlState);
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }

    [Fact]
    public async Task Revision92_el_rechazo_de_una_herramienta_deja_un_warning_con_el_sqlstate_sin_datos_sensibles()
    {
        await db.ResetAsync();
        var credentialMark = Guid.NewGuid().ToString("N");
        var toolMark = Guid.NewGuid().ToString("N");
        var list = JsonSerializer.SerializeToElement(new
        {
            tools = new[] { new { name = "mala", description = toolMark + "\0", inputSchema = new { type = "object" } } },
        });
        await using var server = await RawMcpServer.StartAsync((method, _) => method switch
        {
            "initialize" => new RawMcpServer.Reply(Result: new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { tools = new { } },
                serverInfo = new { name = "falso", version = "1.0.0" },
            }),
            "tools/list" => new RawMcpServer.Reply(Result: list),
            _ => new RawMcpServer.Reply(Error: new { code = -32601, message = "Method not found" }),
        });

        var stdout = new StringWriter();
        var original = Console.Out;
        Console.SetOut(TextWriter.Synchronized(stdout));
        string logDirectory;
        HttpStatusCode status;
        try
        {
            await using var app = new GatewayFactory(db);
            logDirectory = app.LogDirectory;
            using var client = app.CreateInternalClient();
            using var response = await GatewayFactory.RegisterAsync(
                client, "Servidor", server.Url.ToString(), "prueba-" + credentialMark);
            status = response.StatusCode;
        }
        finally
        {
            Console.SetOut(original);
        }

        var logs = new StringBuilder(stdout.ToString());
        foreach (var file in Directory.EnumerateFiles(logDirectory))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            logs.Append(new StreamReader(stream).ReadToEnd());
        }
        var text = logs.ToString();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Contains(text.Split('\n'), line => line.Contains("\"@l\":\"Warning\"") && line.Contains("22021"));
        Assert.DoesNotContain(credentialMark, text);
        Assert.DoesNotContain(toolMark, text);
    }
}
