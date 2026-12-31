using System.Net;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 1.3 (bff): errores y roles de <c>POST /api/servers/{id}/refresh</c>, sin base de datos.</summary>
public class RefreshTests
{
    private static async Task<HttpResponseMessage> PostAsync(
        Func<HttpContext, Task> gatewayReply, string? id = null, string user = RoleUsers.Admin,
        int? timeoutSeconds = null, Action<FakeGateway>? inspect = null)
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => gatewayReply(context));
        using var env = new GatewayEnv(gateway.Url.ToString(), timeoutSeconds);
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users, user);
        var response = await client.SendAsync(Api.WithCookie(
            HttpMethod.Post, $"/api/servers/{id ?? Guid.CreateVersion7().ToString()}/refresh", cookie));
        inspect?.Invoke(gateway);
        return response;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, int code, int? reason = null)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await Api.JsonAsync(response);
        Assert.Equal(code, problem.GetProperty("code").GetInt32());
        if (reason is null) Assert.False(problem.TryGetProperty("reason", out _), "no debería llevar reason");
        else Assert.Equal(reason.Value, problem.GetProperty("reason").GetInt32());
    }

    [Fact]
    public async Task AC5_el_conflicto_de_la_gateway_llega_como_409_code_5()
    {
        using var response = await PostAsync(c => FakeGateway.Problem(c, 409, ErrorCode.ToolConflict));

        await AssertProblemAsync(response, 409, 5);
    }

    [Theory]
    [InlineData(ErrorCode.ServerUnreachable, ConnectionFailureReason.Timeout, 2, 1)]
    [InlineData(ErrorCode.ServerCredentialRejected, null, 22, null)]
    public async Task AC6_el_fallo_de_conexion_llega_como_422_con_su_code_y_su_reason(
        ErrorCode error, ConnectionFailureReason? failure, int code, int? reason)
    {
        using var response = await PostAsync(c => FakeGateway.Problem(c, 422, error, failure));

        await AssertProblemAsync(response, 422, code, reason);
    }

    [Theory]
    [InlineData(RoleUsers.Approver)]
    [InlineData(RoleUsers.Auditor)]
    public async Task AC8_un_Approver_o_un_Auditor_recibe_403_code_12_y_la_gateway_no_recibe_nada(string user)
    {
        var received = -1;
        using var response = await PostAsync(FakeGateway.Hang, user: user, inspect: g => received = g.Count);

        await AssertProblemAsync(response, 403, 12);
        Assert.Equal(0, received);
    }

    [Theory]
    [InlineData("desconocido")]
    [InlineData("x")]
    public async Task Matriz_un_id_desconocido_o_que_no_es_un_UUID_da_404_code_6(string caso)
    {
        using var response = await PostAsync(
            c => FakeGateway.Problem(c, 404, ErrorCode.ServerNotFound), id: caso == "x" ? "x" : null);

        await AssertProblemAsync(response, 404, 6);
    }

    [Theory]
    [InlineData("no_responde")]
    [InlineData("error_500")]
    [InlineData("200_sin_listas")]
    public async Task Matriz_gateway_caida_o_con_respuesta_inesperada_da_503_code_20(string caso)
    {
        using var response = await PostAsync(
            context =>
            {
                if (caso == "no_responde") return FakeGateway.Hang(context);
                context.Response.StatusCode = caso == "error_500" ? 500 : 200;
                context.Response.ContentType = "application/json";
                return context.Response.WriteAsync("{}");
            },
            timeoutSeconds: 1);

        await AssertProblemAsync(response, (int)HttpStatusCode.ServiceUnavailable, 20);
    }
}
