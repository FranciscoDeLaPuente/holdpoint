using System.Net;
using System.Text;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 2.1: validación del cuerpo de <c>PUT /api/tools/{id}/policy</c>, sin base de datos.</summary>
public class ToolPolicyTests
{
    [Fact]
    public async Task AC4_un_cuerpo_sin_policy_con_null_o_fuera_del_enumerado_da_400_con_code_19()
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        foreach (var body in new[] { "{}", """{ "policy": null }""", """{ "policy": 4 }""" })
        {
            var request = Api.WithCookie(HttpMethod.Put, $"/api/tools/{Guid.CreateVersion7()}/policy", cookie);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{body}: {(int)response.StatusCode}");
            Assert.Equal(19, (await Api.JsonAsync(response)).GetProperty("code").GetInt32());
        }
    }
}
