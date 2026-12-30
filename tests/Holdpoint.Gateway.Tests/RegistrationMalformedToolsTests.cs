using System.Net;
using System.Text.Json;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Issue #92: una lista de herramientas mal formada, que el cliente MCP no puede leer, es un fallo de protocolo.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegistrationMalformedToolsTests(PostgresFixture db)
{
    private const string Valid = """{"name":"valida","inputSchema":{"type":"object"}}""";

    [Theory]
    [InlineData("nombre_null", """{"name":null,"inputSchema":{"type":"object"}}""")]
    [InlineData("input_schema_lista", """{"name":"mala","inputSchema":[]}""")]
    [InlineData("input_schema_null", """{"name":"mala","inputSchema":null}""")]
    [InlineData("elemento_null", "null")]
    public async Task Issue92_lista_de_herramientas_mal_formada_da_422_code_3_reason_6_sin_guardar_nada(string caso, string tool)
    {
        Assert.NotEmpty(caso);
        await db.ResetAsync();
        // El JSON va tal cual: un objeto tipado no permite declarar estas herramientas.
        var list = JsonDocument.Parse($$"""{"tools":[{{Valid}},{{tool}}]}""").RootElement.Clone();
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
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await GatewayFactory.RegisterAsync(
            client, "Servidor", server.Url.ToString(), "prueba-" + Guid.NewGuid().ToString("N"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await GatewayFactory.JsonAsync(response);
        Assert.Equal(
            (3, 6), (body.GetProperty("code").GetInt32(), body.GetProperty("reason").GetInt32()));
        // Se llegó a pedir la lista: el fallo es al leerla.
        lock (server.Requests) Assert.Contains(server.Requests, r => r.Method == "tools/list");
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }
}
