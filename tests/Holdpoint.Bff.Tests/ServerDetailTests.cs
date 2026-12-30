using System.Net;
using System.Text.Json;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 1.2: lectura de un servidor sin base de datos (roles e id mal formado).</summary>
public class ServerDetailTests
{
    [Theory]
    [InlineData(RoleUsers.Approver)]
    [InlineData(RoleUsers.Auditor)]
    public async Task AC5_un_Approver_o_un_Auditor_recibe_403_con_code_12_al_pedir_un_servidor(string username)
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users, username);

        using var response = await client.SendAsync(
            Api.WithCookie(HttpMethod.Get, $"/api/servers/{Guid.CreateVersion7()}", cookie));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(12, (await Api.JsonAsync(response)).GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task Matriz_un_id_que_no_es_un_UUID_da_404_con_code_6_como_uno_que_no_existe()
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/api/servers/x", cookie));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await Api.JsonAsync(response);
        Assert.Equal(6, problem.GetProperty("code").GetInt32());
        Assert.Equal("server_not_found", problem.GetProperty("codeDesc").GetString());
    }
}
