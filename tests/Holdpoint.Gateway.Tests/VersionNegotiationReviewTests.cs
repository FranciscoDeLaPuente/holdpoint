using System.Net;
using System.Text.Json;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.1, puntos 27 y 28 de la revisión: cuándo un fallo de versión es «sin versión común» y cuándo «no es MCP».</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class VersionNegotiationReviewTests(PostgresFixture db)
{
    private static RawMcpServer.Reply Initialize(string version) => new(Result: new
    {
        protocolVersion = version,
        capabilities = new { tools = new { } },
        serverInfo = new { name = "futuro", version = "1.0.0" },
    });

    private static RawMcpServer.Reply MethodNotFound() => new(Error: new { code = -32601, message = "Method not found" });

    private static RawMcpServer.Reply UnsupportedVersionError() => new(Error: new
    {
        code = -32022,
        message = "Versión no soportada",
        data = new { supported = new[] { "2099-01-01" }, requested = "2026-07-28" },
    });

    private async Task<(HttpStatusCode Status, JsonElement Body)> RegisterAsync(RawMcpServer server)
    {
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        using var response = await GatewayFactory.RegisterAsync(
            client, "Servidor", server.Url.ToString(), "prueba-" + Guid.NewGuid().ToString("N"));
        return (response.StatusCode, await GatewayFactory.JsonAsync(response));
    }

    private async Task AssertNothingSavedAsync()
    {
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }

    [Fact]
    public async Task Revision_28a_server_discover_con_32601_e_initialize_con_version_desconocida_da_reason_8_con_la_version_en_el_detail()
    {
        await db.ResetAsync();
        await using var server = await RawMcpServer.StartAsync((method, _) => method switch
        {
            "initialize" => Initialize("2099-01-01"),
            _ => MethodNotFound(),
        });

        var (status, body) = await RegisterAsync(server);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal(2, body.GetProperty("code").GetInt32());
        Assert.Equal(8, body.GetProperty("reason").GetInt32());
        Assert.Contains("2099-01-01", body.GetProperty("detail").GetString());
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Revision_28b_error_32022_en_server_discover_y_en_initialize_da_422_code_2_reason_8()
    {
        await db.ResetAsync();
        await using var server = await RawMcpServer.StartAsync((_, _) => UnsupportedVersionError());

        var (status, body) = await RegisterAsync(server);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal(2, body.GetProperty("code").GetInt32());
        Assert.Equal(8, body.GetProperty("reason").GetInt32());
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Revision_27_un_error_jsonrpc_32602_de_initialize_no_cuenta_como_version_incompatible_y_da_code_3_reason_6()
    {
        await db.ResetAsync();
        await using var server = await RawMcpServer.StartAsync((method, _) => method switch
        {
            "initialize" => new RawMcpServer.Reply(Error: new { code = -32602, message = "Unsupported protocol version" }),
            _ => MethodNotFound(),
        });

        var (status, body) = await RegisterAsync(server);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal(3, body.GetProperty("code").GetInt32());
        Assert.Equal(6, body.GetProperty("reason").GetInt32());
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Revision_27_un_error_jsonrpc_con_header_mismatch_protocol_version_da_code_3_reason_6()
    {
        await db.ResetAsync();
        await using var server = await RawMcpServer.StartAsync(
            (_, _) => new RawMcpServer.Reply(Error: new { code = -32600, message = "Header mismatch: protocol version" }));

        var (status, body) = await RegisterAsync(server);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status);
        Assert.Equal(3, body.GetProperty("code").GetInt32());
        Assert.Equal(6, body.GetProperty("reason").GetInt32());
        await AssertNothingSavedAsync();
    }
}
