using System.Net;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 0.6, spec 1 (roles por endpoint en el bff): AC-1 a AC-3, con el bff en memoria.</summary>
public class RolesPerEndpointTests
{
    [Fact]
    public async Task AC1_todos_los_endpoints_salvo_el_login_declaran_los_roles_que_exigen()
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient(); // arranca el host

        var endpoints = app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(RoleHarness.IsBffController)
            .ToList();
        Assert.NotEmpty(endpoints);

        var violations = endpoints.Select(RoleHarness.CheckEndpoint).Where(v => v is not null).ToList();

        Assert.True(violations.Count == 0, "Endpoints sin roles: " + string.Join("; ", violations));
    }

    [Theory]
    [InlineData(RoleUsers.Admin)]
    [InlineData(RoleUsers.Approver)]
    [InlineData(RoleUsers.Auditor)]
    public async Task AC1_me_y_logout_responden_a_cada_rol(string username)
    {
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await RoleHarness.LoginCookieAsync(client, users, username);

        using var me = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/api/auth/me", cookie));
        using var logout = await client.SendAsync(Api.WithCookie(HttpMethod.Post, "/api/auth/logout", cookie));

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }

    [Fact]
    public async Task AC2_un_usuario_sin_el_rol_que_exige_un_endpoint_recibe_403_con_code_12()
    {
        var (app, users) = RoleHarness.CreateWithProbes();
        await using var _ = app;
        using var client = app.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false,
        });
        var cookie = await RoleHarness.LoginCookieAsync(client, users, RoleUsers.Auditor);

        using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/test/admin", cookie));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await Api.JsonAsync(response);
        Assert.Equal(403, body.GetProperty("status").GetInt32());
        Assert.Equal(12, body.GetProperty("code").GetInt32());
        Assert.Equal("forbidden", body.GetProperty("codeDesc").GetString());
    }

    [Fact]
    public async Task AC3_un_usuario_con_varios_roles_tiene_todos_en_sus_claims_y_puede_llamar_a_un_endpoint_de_cada_uno()
    {
        var (app, users) = RoleHarness.CreateWithProbes();
        await using var _ = app;
        using var client = app.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false,
        });
        var cookie = await RoleHarness.LoginCookieAsync(client, users, RoleUsers.AllRoles);

        using var claims = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/test/claims", cookie));
        Assert.Equal(HttpStatusCode.OK, claims.StatusCode);
        var roles = (await Api.JsonAsync(claims)).EnumerateArray().Select(r => r.GetString()).Order().ToArray();
        Assert.Equal(["1", "2", "3"], roles);

        foreach (var path in new[] { "/test/admin", "/test/approver", "/test/auditor" })
        {
            using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Get, path, cookie));
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path}: {(int)response.StatusCode}");
        }
    }
}
