using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Servidor JSON-RPC mínimo escrito a mano: responde lo que diga el manejador y registra cada petición.</summary>
public sealed class RawMcpServer : IAsyncDisposable
{
    /// <summary>Respuesta a una petición: un resultado o un error JSON-RPC.</summary>
    public sealed record Reply(object? Result = null, object? Error = null);

    /// <summary>Petición recibida: el cuerpo JSON-RPC y la cabecera MCP-Protocol-Version, si viene.</summary>
    public sealed record RequestInfo(JsonElement Body, string? ProtocolVersionHeader);

    private readonly WebApplication _app;
    public List<(string Method, string? Authorization)> Requests { get; } = [];
    public Uri Url { get; private set; } = null!;

    private RawMcpServer(WebApplication app) => _app = app;

    public static async Task<RawMcpServer> StartAsync(Func<string, RequestInfo, Reply> handler)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        var server = new RawMcpServer(app);
        app.Run(async context =>
        {
            using var doc = JsonDocument.Parse(await new StreamReader(context.Request.Body).ReadToEndAsync());
            var root = doc.RootElement;
            var method = root.GetProperty("method").GetString() ?? "";
            lock (server.Requests) server.Requests.Add((method, context.Request.Headers.Authorization.ToString()));
            if (!root.TryGetProperty("id", out var id))
            {
                context.Response.StatusCode = 202; // notificación
                return;
            }
            var header = context.Request.Headers["MCP-Protocol-Version"].ToString();
            var reply = handler(method, new RequestInfo(root, string.IsNullOrEmpty(header) ? null : header));
            context.Response.ContentType = "application/json";
            var json = reply.Error is not null
                ? JsonSerializer.Serialize(new { jsonrpc = "2.0", id, error = reply.Error })
                : JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result = reply.Result ?? new { } });
            await context.Response.WriteAsync(json);
        });
        await app.StartAsync();
        server.Url = new Uri(new Uri(app.Urls.First()), "/mcp");
        return server;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

/// <summary>Historia 1.1, matriz I/O: servidor MCP sin versión común con el cliente.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class VersionNegotiationTests(PostgresFixture db)
{
    /// <summary>Versión que pide el cliente: de _meta o de la cabecera MCP-Protocol-Version; si no viene, 2026-07-28.</summary>
    private static string RequestedVersion(RawMcpServer.RequestInfo request)
    {
        if (request.Body.TryGetProperty("params", out var p)
            && p.TryGetProperty("_meta", out var meta)
            && meta.TryGetProperty("io.modelcontextprotocol/protocolVersion", out var v)
            && v.ValueKind == JsonValueKind.String)
        {
            return v.GetString()!;
        }
        return request.ProtocolVersionHeader ?? "2026-07-28";
    }

    [Fact]
    public async Task Matriz_sin_version_comun_da_422_code_2_reason_8_y_no_guarda_nada()
    {
        await db.ResetAsync();
        await using var server = await RawMcpServer.StartAsync((method, request) => method switch
        {
            "server/discover" => new RawMcpServer.Reply(Error: new
            {
                code = -32022,
                message = "Versión no soportada",
                data = new { supported = new[] { "2099-01-01" }, requested = RequestedVersion(request) },
            }),
            "initialize" => new RawMcpServer.Reply(Result: new
            {
                protocolVersion = "2099-01-01",
                capabilities = new { tools = new { } },
                serverInfo = new { name = "futuro", version = "1.0.0" },
            }),
            "tools/list" => new RawMcpServer.Reply(Result: new { tools = Array.Empty<object>() }),
            _ => new RawMcpServer.Reply(),
        });
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await GatewayFactory.RegisterAsync(
            client, "Servidor", server.Url.ToString(), "prueba-" + Guid.NewGuid().ToString("N"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await GatewayFactory.JsonAsync(response);
        Assert.Equal(2, body.GetProperty("code").GetInt32());
        Assert.Equal(8, body.GetProperty("reason").GetInt32());
        Assert.Equal("unsupported_version", body.GetProperty("reasonDesc").GetString());
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }
}
