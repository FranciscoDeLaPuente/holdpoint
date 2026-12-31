using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>
/// Servidor MCP falso y cambiante en 127.0.0.1:0: entre el alta y la relectura se le puede cambiar la lista,
/// exigirle un Bearer, dejarlo sin responder o retener la respuesta de <c>tools/list</c>.
/// </summary>
public sealed class MutableMcpServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly CancellationTokenSource _stop = new();

    /// <summary>Lo que devuelve <c>tools/list</c> (cada elemento se serializa tal cual).</summary>
    public volatile object?[] Tools = [];

    /// <summary>Si no es null, toda petición sin «Bearer {Token}» recibe 401.</summary>
    public volatile string? Token;

    /// <summary>No responde a nada.</summary>
    public volatile bool Silent;

    /// <summary>Se espera, con la lista ya leída, antes de responder a <c>tools/list</c>.</summary>
    public volatile Func<Task>? BeforeToolsReply;

    public List<(string Method, string Authorization)> Requests { get; } = [];
    public Uri Url { get; private set; } = null!;

    private MutableMcpServer(WebApplication app) => _app = app;

    public static object Tool(string name, bool? readOnly = null, bool? destructive = null, string description = "d")
    {
        var tool = new Dictionary<string, object?>
        {
            ["name"] = name,
            ["description"] = description,
            ["inputSchema"] = new { type = "object" },
        };
        if (readOnly is not null || destructive is not null)
        {
            var annotations = new Dictionary<string, object?>();
            if (readOnly is not null) annotations["readOnlyHint"] = readOnly;
            if (destructive is not null) annotations["destructiveHint"] = destructive;
            tool["annotations"] = annotations;
        }
        return tool;
    }

    public static async Task<MutableMcpServer> StartAsync(params object?[] tools)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        var server = new MutableMcpServer(app) { Tools = tools };
        app.Run(server.HandleAsync);
        await app.StartAsync();
        server.Url = new Uri(new Uri(app.Urls.First()), "/mcp");
        return server;
    }

    private async Task HandleAsync(HttpContext context)
    {
        var text = await new StreamReader(context.Request.Body).ReadToEndAsync();
        if (text.Length == 0)
        {
            context.Response.StatusCode = 405;
            return;
        }
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        var method = root.GetProperty("method").GetString() ?? "";
        var authorization = context.Request.Headers.Authorization.ToString();
        lock (Requests) Requests.Add((method, authorization));

        if (Silent)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, _stop.Token);
            try { await Task.Delay(TimeSpan.FromSeconds(30), linked.Token); }
            catch (OperationCanceledException) { }
            return;
        }
        if (Token is { } token && authorization != "Bearer " + token)
        {
            context.Response.StatusCode = 401;
            return;
        }
        if (!root.TryGetProperty("id", out var id))
        {
            context.Response.StatusCode = 202;
            return;
        }

        object reply;
        if (method == "initialize")
        {
            reply = new
            {
                jsonrpc = "2.0",
                id,
                result = new
                {
                    protocolVersion = "2025-06-18",
                    capabilities = new { tools = new { } },
                    serverInfo = new { name = "cambiante", version = "1.0.0" },
                },
            };
        }
        else if (method == "tools/list")
        {
            var tools = Tools;
            if (BeforeToolsReply is { } wait) await wait();
            reply = new { jsonrpc = "2.0", id, result = new { tools } };
        }
        else
        {
            reply = new { jsonrpc = "2.0", id, error = new { code = -32601, message = "Method not found" } };
        }
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(reply));
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _app.StopAsync();
        await _app.DisposeAsync();
        _stop.Dispose();
    }
}

/// <summary>Alta, relectura y lectura de la base para las pruebas de la historia 1.3.</summary>
internal static class Refresh
{
    public static async Task<Guid> RegisterAsync(HttpClient client, string name, MutableMcpServer server, string? credential = null)
    {
        using var response = await client.PostAsync("/internal/servers", new StringContent(
            JsonSerializer.Serialize(new { name, url = server.Url.ToString(), credential }), Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await GatewayFactory.JsonAsync(response)).GetProperty("id").GetGuid();
    }

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid id) =>
        client.PostAsync($"/internal/servers/{id}/refresh", null);

    /// <summary>Relee, exige 200 y devuelve las tres listas.</summary>
    public static async Task<(string[] Added, string[] Retired, string[] Changed)> OkAsync(HttpClient client, Guid id)
    {
        using var response = await PostAsync(client, id);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await GatewayFactory.JsonAsync(response);
        string[] Names(string property) => [.. body.GetProperty(property).EnumerateArray().Select(e => e.GetString()!)];
        return (Names("added"), Names("retired"), Names("changed"));
    }

    public static async Task ProblemAsync(HttpResponseMessage response, HttpStatusCode status, int code, int? reason = null)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await GatewayFactory.JsonAsync(response);
        Assert.Equal(code, body.GetProperty("code").GetInt32());
        if (reason is null) Assert.False(body.TryGetProperty("reason", out _), "no debería llevar reason");
        else Assert.Equal(reason.Value, body.GetProperty("reason").GetInt32());
    }

    public static async Task<T> ScalarAsync<T>(PostgresFixture db, string sql)
    {
        await using var conn = new NpgsqlConnection(db.AdminConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        var value = await cmd.ExecuteScalarAsync();
        return value is DBNull or null ? default! : (T)value;
    }

    /// <summary>Todas las filas de las tres tablas, para comprobar que no cambia ninguna.</summary>
    public static Task<string> SnapshotAsync(PostgresFixture db) => ScalarAsync<string>(db,
        "SELECT concat_ws(E'\\n', " +
        "(SELECT string_agg(s::text, E'\\n' ORDER BY s.id) FROM servers s), " +
        "(SELECT string_agg(t::text, E'\\n' ORDER BY t.id) FROM tools t), " +
        "(SELECT string_agg(o::text, E'\\n' ORDER BY o.tools_id) FROM tool_settings o))");

    public static Task<string> ActiveNamesAsync(PostgresFixture db) => ScalarAsync<string>(db,
        "SELECT coalesce(string_agg(name, ',' ORDER BY name), '') FROM tools WHERE is_active");

    public static Task<DateTime> ReadAtAsync(PostgresFixture db, Guid id) =>
        ScalarAsync<DateTime>(db, $"SELECT tools_read_at FROM servers WHERE id = '{id}'");

    public static string ReadLogs(string stdout, string logDirectory)
    {
        var logs = new StringBuilder(stdout);
        foreach (var file in Directory.EnumerateFiles(logDirectory))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            logs.Append(new StreamReader(stream).ReadToEnd());
        }
        return logs.ToString();
    }
}
