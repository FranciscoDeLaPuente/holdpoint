using System.Net;
using System.Text.Json;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 1.1 (spec 1.1.2): filas de la matriz de entrada y salida sin criterio propio.</summary>
public class ServerMatrixTests
{
    private static async Task<(HttpResponseMessage Response, int GatewayCalls)> RegisterAsync(Func<HttpContext, Task> respond)
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => respond(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);
        var response = await ServerApi.PostAsync(client, cookie,
            ServerApi.Body("Gestor", "http://sample-server:8080/mcp", "prueba-" + Guid.NewGuid().ToString("N")));
        return (response, gateway.Count);
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, ErrorCode code, string codeDesc)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal((int)code, problem.GetProperty("code").GetInt32());
        Assert.Equal(codeDesc, problem.GetProperty("codeDesc").GetString());
    }

    [Fact]
    public async Task Matriz_400_de_la_gateway_da_400_invalid_request()
    {
        var (response, calls) = await RegisterAsync(c => FakeGateway.Problem(c, 400, ErrorCode.InvalidRequest));
        using (response)
        {
            await AssertProblem(response, HttpStatusCode.BadRequest, ErrorCode.InvalidRequest, "invalid_request");
            Assert.Equal(1, calls);
        }
    }

    [Fact]
    public async Task Matriz_respuesta_inesperada_de_la_gateway_da_503_gateway_unavailable()
    {
        var cases = new (string Label, Func<HttpContext, Task> Respond)[]
        {
            ("500", c => { c.Response.StatusCode = 500; return Task.CompletedTask; }),
            ("401 sin cuerpo", c => { c.Response.StatusCode = 401; return Task.CompletedTask; }),
            ("422 con code desconocido", c => FakeGateway.Problem(c, 422, ErrorCode.SessionNotFound)),
        };
        foreach (var (label, respond) in cases)
        {
            var (response, calls) = await RegisterAsync(respond);
            using (response)
            {
                Assert.True(response.StatusCode == HttpStatusCode.ServiceUnavailable, $"{label}: estado {(int)response.StatusCode}");
                await AssertProblem(response, HttpStatusCode.ServiceUnavailable, ErrorCode.GatewayUnavailable, "gateway_unavailable");
                Assert.Equal(1, calls);
            }
        }
    }
}
