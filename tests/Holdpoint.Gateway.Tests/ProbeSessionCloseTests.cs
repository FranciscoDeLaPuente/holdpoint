using System.Net;
using System.Text.Json;
using Holdpoint.Domain;
using Holdpoint.Gateway.Adapters;
using Holdpoint.Gateway.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Issue #99: el plazo y la cancelación de la sonda cubren también el <c>DELETE</c> que cierra la sesión MCP.</summary>
public sealed class ProbeSessionCloseTests
{
    private const string Credential = "secreto-de-prueba";

    // Muy por debajo de los ~100 s que espera el cliente HTTP, y muy por encima del plazo de la sonda.
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(2);

    private static Task<IReadOnlyList<DiscoveredTool>> ListAsync(
        SessionServer server, TimeSpan timeout, CancellationToken cancellationToken) =>
        new McpProbe(NullLogger<McpProbe>.Instance).ListToolsAsync(server.Url, Credential, timeout, cancellationToken);

    [Fact]
    public async Task Un_cierre_sin_respuesta_no_estropea_la_lista_leida_bien()
    {
        await using var server = await SessionServer.StartAsync(hangList: false, hangDelete: true);

        var tools = await ListAsync(server, Deadline, TestContext.Current.CancellationToken)
            .WaitAsync(Margin, TestContext.Current.CancellationToken);

        Assert.Equal("t1", Assert.Single(tools).Name);
        await server.DeleteReceived.WaitAsync(Margin, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Congelado_en_tools_list_y_en_el_cierre_falla_por_Timeout_dentro_del_plazo()
    {
        await using var server = await SessionServer.StartAsync(hangList: true, hangDelete: true);

        var error = await Assert.ThrowsAsync<ProbeException>(() =>
            ListAsync(server, Deadline, TestContext.Current.CancellationToken)
                .WaitAsync(Margin, TestContext.Current.CancellationToken));

        Assert.Equal(ErrorCode.ServerUnreachable, error.Code);
        Assert.Equal(ConnectionFailureReason.Timeout, error.Reason);
        Assert.True(server.ListReceived.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task La_cancelacion_de_quien_llama_corta_tambien_el_cierre()
    {
        await using var server = await SessionServer.StartAsync(hangList: true, hangDelete: true);
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        // Plazo largo: solo la cancelación puede terminar la llamada a tiempo.
        var call = ListAsync(server, TimeSpan.FromSeconds(60), caller.Token);
        // Se cancela con la sesión ya abierta, cuando el servidor ha recibido tools/list.
        await server.ListReceived.WaitAsync(Margin, TestContext.Current.CancellationToken);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            call.WaitAsync(Margin, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Un_servidor_sano_recibe_el_cierre_con_su_sesion_y_la_credencial()
    {
        await using var server = await SessionServer.StartAsync(hangList: false, hangDelete: false);

        var tools = await ListAsync(server, Deadline, TestContext.Current.CancellationToken)
            .WaitAsync(Margin, TestContext.Current.CancellationToken);

        Assert.Equal("t1", Assert.Single(tools).Name);
        var delete = await server.DeleteReceived.WaitAsync(Margin, TestContext.Current.CancellationToken);
        Assert.Equal(SessionServer.SessionId, delete.SessionId);
        Assert.Equal("Bearer " + Credential, delete.Authorization);
    }

    /// <summary>Servidor MCP falso con sesión, que puede dejar sin respuesta <c>tools/list</c> y el <c>DELETE</c> de cierre.</summary>
    private sealed class SessionServer : IAsyncDisposable
    {
        public const string SessionId = "sesion-de-prueba";

        private readonly CancellationTokenSource _release = new();
        private readonly TaskCompletionSource _list = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<(string SessionId, string Authorization)> _delete =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly bool _hangList;
        private readonly bool _hangDelete;
        private WebApplication _app = null!;

        private SessionServer(bool hangList, bool hangDelete) => (_hangList, _hangDelete) = (hangList, hangDelete);

        public Uri Url { get; private set; } = null!;

        /// <summary>Se completa al recibir <c>tools/list</c>.</summary>
        public Task ListReceived => _list.Task;

        /// <summary>Se completa al recibir el <c>DELETE</c>, con las cabeceras que traía.</summary>
        public Task<(string SessionId, string Authorization)> DeleteReceived => _delete.Task;

        public static async Task<SessionServer> StartAsync(bool hangList, bool hangDelete)
        {
            var server = new SessionServer(hangList, hangDelete);
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0));
            server._app = builder.Build();
            server._app.Run(server.HandleAsync);
            await server._app.StartAsync();
            server.Url = new Uri(server._app.Urls.First() + "/mcp");
            return server;
        }

        private async Task HandleAsync(HttpContext context)
        {
            if (HttpMethods.IsDelete(context.Request.Method))
            {
                _delete.TrySetResult((
                    context.Request.Headers["Mcp-Session-Id"].ToString(),
                    context.Request.Headers.Authorization.ToString()));
                if (_hangDelete)
                {
                    await HangAsync(context);
                }
                return;
            }
            if (!HttpMethods.IsPost(context.Request.Method))
            {
                context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
                return;
            }

            using var request = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            var method = request.RootElement.GetProperty("method").GetString();
            if (!request.RootElement.TryGetProperty("id", out var id))
            {
                context.Response.StatusCode = StatusCodes.Status202Accepted;
                return;
            }

            object? result = null;
            if (method == "initialize")
            {
                context.Response.Headers["Mcp-Session-Id"] = SessionId;
                result = new
                {
                    protocolVersion = "2025-06-18",
                    capabilities = new { tools = new { } },
                    serverInfo = new { name = "con-sesion", version = "1.0.0" },
                };
            }
            else if (method == "tools/list")
            {
                _list.TrySetResult();
                if (_hangList)
                {
                    await HangAsync(context);
                    return;
                }
                result = new { tools = new[] { new { name = "t1", inputSchema = new { type = "object" } } } };
            }

            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(result is null
                ? new { jsonrpc = "2.0", id, error = (object)new { code = -32601, message = "Method not found" } }
                : (object)new { jsonrpc = "2.0", id, result }));
        }

        /// <summary>No contesta hasta que el cliente desiste o se libera el servidor.</summary>
        private async Task HangAsync(HttpContext context)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, _release.Token);
            try
            {
                await Task.Delay(Timeout.Infinite, linked.Token);
            }
            catch (OperationCanceledException)
            {
                context.Abort();
            }
        }

        public async ValueTask DisposeAsync()
        {
            // Suelta las peticiones colgadas antes de parar, para no esperarlas.
            await _release.CancelAsync();
            await _app.DisposeAsync();
            _release.Dispose();
        }
    }
}
