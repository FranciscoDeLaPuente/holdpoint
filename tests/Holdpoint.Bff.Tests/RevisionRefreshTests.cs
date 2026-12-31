using Holdpoint.Domain;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 1.3 (bff): huecos de pruebas que encontró la revisión.</summary>
public class RevisionRefreshTests
{
    [Fact]
    public async Task Revision_un_404_code_6_de_la_gateway_en_el_alta_es_inesperado_y_da_503_code_20()
    {
        await using var gateway = await FakeGateway.StartAsync(
            (_, context) => FakeGateway.Problem(context, 404, ErrorCode.ServerNotFound));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        using var response = await ServerApi.PostAsync(
            client, cookie, ServerApi.Body("Gestor", "http://servidor/mcp", "prueba-credencial"));

        Assert.Equal(503, (int)response.StatusCode);
        Assert.Equal(20, (await Api.JsonAsync(response)).GetProperty("code").GetInt32());
    }
}
