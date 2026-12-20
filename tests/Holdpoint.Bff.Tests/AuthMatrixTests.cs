using System.Net;
using System.Text;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Filas de la matriz I/O de la spec 0.5.1 no cubiertas por los AC, con el bff en memoria.</summary>
public class AuthMatrixTests
{
    public static TheoryData<string, string> InvalidBodies => new()
    {
        { "falta username", """{ "password": "prueba-cualquiera" }""" },
        { "falta password", """{ "username": "todo" }""" },
        { "no es JSON", "username=todo&password=prueba-cualquiera" },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Matrix_cuerpo_de_login_invalido_responde_400_con_code_19_y_sin_cookie(string caso, string body)
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient();

        using var response = await client.PostAsync("/api/auth/login",
            new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{caso}: {(int)response.StatusCode}");
        var problem = await Api.JsonAsync(response);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal(19, problem.GetProperty("code").GetInt32());
        Assert.Equal("invalid_request", problem.GetProperty("codeDesc").GetString());
        Assert.Empty(Api.SetCookies(response));
    }

    [Fact]
    public async Task Matrix_fuera_de_development_la_cookie_lleva_secure()
    {
        await using var app = new BffFactory(environment: "Production");
        using var client = app.CreateApiClient();

        using var login = await Api.LoginAsync(client, BffFactory.AllRolesUser, app.AllRolesPassword);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = Assert.Single(Api.SetCookies(login));
        var attributes = cookie.Split(';').Skip(1).Select(a => a.Trim().ToLowerInvariant());
        Assert.Contains("secure", attributes);
    }
}
