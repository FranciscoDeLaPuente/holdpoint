using System.Net;
using System.Text.Json;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 0.5, parte de la API del acceso al panel (AC-1 a AC-4), con el bff en memoria.</summary>
public class AuthTests
{
    private static void AssertProblem(JsonElement body, int status, int code, string codeDesc)
    {
        Assert.Equal(status, body.GetProperty("status").GetInt32());
        Assert.Equal(code, body.GetProperty("code").GetInt32());
        Assert.Equal(codeDesc, body.GetProperty("codeDesc").GetString());
    }

    [Fact]
    public async Task AC1_login_correcto_responde_200_con_el_usuario_y_una_cookie_httponly_samesite_strict()
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient();

        using var response = await Api.LoginAsync(client, BffFactory.AllRolesUser, app.AllRolesPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Api.JsonAsync(response);
        Assert.Equal(BffFactory.AllRolesUser, body.GetProperty("username").GetString());
        Assert.Equal(BffFactory.AllRolesDisplayName, body.GetProperty("displayName").GetString());
        var roles = body.GetProperty("roles").EnumerateArray().Select(r => r.GetInt32()).Order().ToArray();
        Assert.Equal([1, 2, 3], roles); // Admin, Approver y Auditor, como números de Role

        var cookies = Api.SetCookies(response);
        Assert.Contains(cookies, c =>
            c.Contains("httponly", StringComparison.OrdinalIgnoreCase)
            && c.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase));

        // Con esa cookie, /me devuelve el mismo usuario.
        using var me = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/api/auth/me", Api.SessionCookie(response)));
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var meBody = await Api.JsonAsync(me);
        Assert.Equal(BffFactory.AllRolesUser, meBody.GetProperty("username").GetString());
        Assert.Equal(BffFactory.AllRolesDisplayName, meBody.GetProperty("displayName").GetString());
        Assert.Equal([1, 2, 3], meBody.GetProperty("roles").EnumerateArray().Select(r => r.GetInt32()).Order().ToArray());
    }

    [Fact]
    public async Task AC2_usuario_o_contrasena_incorrectos_dan_el_mismo_401_con_code_1()
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient();

        using var wrongPassword = await Api.LoginAsync(client, BffFactory.AllRolesUser, "prueba-" + Guid.NewGuid().ToString("N"));
        using var unknownUser = await Api.LoginAsync(client, "no-existe-" + Guid.NewGuid().ToString("N"), app.AllRolesPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);

        var a = await Api.JsonAsync(wrongPassword);
        var b = await Api.JsonAsync(unknownUser);
        AssertProblem(a, 401, 1, "invalid_credentials");
        AssertProblem(b, 401, 1, "invalid_credentials");

        // Igual en los dos casos: no se distingue si falla el usuario o la contraseña.
        foreach (var field in new[] { "type", "title", "status", "detail", "code", "codeDesc" })
        {
            var hasA = a.TryGetProperty(field, out var va);
            var hasB = b.TryGetProperty(field, out var vb);
            Assert.Equal(hasA, hasB);
            if (hasA)
            {
                Assert.Equal(va.GetRawText(), vb.GetRawText());
            }
        }

        Assert.Empty(Api.SetCookies(wrongPassword));
        Assert.Empty(Api.SetCookies(unknownUser));
    }

    [Fact]
    public async Task AC3_sin_sesion_me_y_logout_responden_401_con_code_13()
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient();

        using var me = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/api/auth/me", null));
        using var logout = await client.SendAsync(Api.WithCookie(HttpMethod.Post, "/api/auth/logout", null));

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, logout.StatusCode);
        AssertProblem(await Api.JsonAsync(me), 401, 13, "unauthenticated");
        AssertProblem(await Api.JsonAsync(logout), 401, 13, "unauthenticated");
    }

    [Fact]
    public async Task AC4_logout_responde_204_y_la_cookie_deja_de_valer_aunque_se_reenvie()
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient();

        using var login = await Api.LoginAsync(client, BffFactory.AuditorUser, app.AuditorPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = Api.SessionCookie(login);

        // Control: antes de salir, la cookie vale.
        using var before = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/api/auth/me", cookie));
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        var meBody = await Api.JsonAsync(before);
        Assert.Equal(BffFactory.AuditorUser, meBody.GetProperty("username").GetString());
        Assert.Equal(BffFactory.AuditorDisplayName, meBody.GetProperty("displayName").GetString());
        Assert.Equal([3], meBody.GetProperty("roles").EnumerateArray().Select(r => r.GetInt32()).ToArray());

        using var logout = await client.SendAsync(Api.WithCookie(HttpMethod.Post, "/api/auth/logout", cookie));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        // La misma cookie, reenviada tras salir, ya no vale.
        using var after = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/api/auth/me", cookie));
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        AssertProblem(await Api.JsonAsync(after), 401, 13, "unauthenticated");
    }
}
