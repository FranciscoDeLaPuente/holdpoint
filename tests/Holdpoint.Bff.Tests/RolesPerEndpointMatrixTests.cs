using System.Net;
using Holdpoint.Bff.Controllers;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Filas de la matriz I/O de la spec 0.6.1 (roles por endpoint), con el bff en memoria.</summary>
public class RolesPerEndpointMatrixTests
{
    private static HttpClient Client(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false,
        });

    private static RouteEndpoint Build(string display, params object[] metadata) =>
        new(_ => Task.CompletedTask, RoutePatternFactory.Parse("api/x"), 0,
            new EndpointMetadataCollection(metadata), display);

    [Fact]
    public async Task Matrix_rol_que_falta_responde_403_code_12_forbidden_sin_cuerpo_de_la_operacion()
    {
        var (app, users) = RoleHarness.CreateWithProbes();
        await using var _ = app;
        using var client = Client(app);
        var cookie = await RoleHarness.LoginCookieAsync(client, users, RoleUsers.Auditor);

        using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/test/admin", cookie));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(RoleProbeController.ExecutedMarker, text);
        var body = await Api.JsonAsync(response);
        Assert.Equal(12, body.GetProperty("code").GetInt32());
        Assert.Equal("forbidden", body.GetProperty("codeDesc").GetString());
    }

    [Fact]
    public async Task Matrix_rol_presente_responde_200()
    {
        var (app, users) = RoleHarness.CreateWithProbes();
        await using var _ = app;
        using var client = Client(app);
        var cookie = await RoleHarness.LoginCookieAsync(client, users, RoleUsers.Admin);

        using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/test/admin", cookie));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Matrix_varios_roles_responde_200_en_un_endpoint_de_cada_rol()
    {
        var (app, users) = RoleHarness.CreateWithProbes();
        await using var _ = app;
        using var client = Client(app);
        var cookie = await RoleHarness.LoginCookieAsync(client, users, RoleUsers.AllRoles);

        foreach (var path in new[] { "/test/admin", "/test/approver", "/test/auditor" })
        {
            using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Get, path, cookie));
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path}: {(int)response.StatusCode}");
        }
    }

    [Fact]
    public async Task Matrix_sin_sesion_en_endpoint_con_rol_responde_401_code_13_no_403()
    {
        var (app, _) = RoleHarness.CreateWithProbes();
        await using var __ = app;
        using var client = Client(app);

        using var response = await client.SendAsync(Api.WithCookie(HttpMethod.Get, "/test/admin", null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await Api.JsonAsync(response);
        Assert.Equal(13, body.GetProperty("code").GetInt32());
    }

    [Fact]
    public void Matrix_authorize_sin_roles_se_marca_por_nombre_y_requireroles_declara_los_roles()
    {
        var sinRoles = Build("GET /api/sin-roles", new AuthorizeAttribute());
        var violation = RoleHarness.CheckEndpoint(sinRoles);
        Assert.NotNull(violation);
        Assert.Contains("GET /api/sin-roles", violation);

        // Control: la declaración real de roles sí cumple, y escribe «1,3» (cualquiera de ellos).
        var attribute = new RequireRolesAttribute(Role.Admin, Role.Auditor);
        Assert.Equal("1,3", attribute.Roles);
        Assert.Null(RoleHarness.CheckEndpoint(Build("GET /api/con-roles", attribute)));
    }

    [Fact]
    public void Matrix_authorize_con_roles_por_nombre_se_marca_porque_los_claims_llevan_numeros()
    {
        var porNombre = Build("GET /api/por-nombre", new AuthorizeAttribute { Roles = "Admin" });

        var violation = RoleHarness.CheckEndpoint(porNombre);

        Assert.NotNull(violation);
        Assert.Contains("GET /api/por-nombre", violation);
        // Control: declarado con Role, sí cumple.
        Assert.Null(RoleHarness.CheckEndpoint(Build("GET /api/con-role", new RequireRolesAttribute(Role.Admin))));
    }

    [Fact]
    public void Matrix_allowanonymous_fuera_del_login_se_marca_por_nombre()
    {
        var anonimo = Build("GET /api/abierto", new AllowAnonymousAttribute());

        var violation = RoleHarness.CheckEndpoint(anonimo);

        Assert.NotNull(violation);
        Assert.Contains("GET /api/abierto", violation);
        // Control: solo el login puede ser anónimo, y para el real la declaración de roles es obligatoria.
        Assert.Null(RoleHarness.CheckEndpoint(new RouteEndpoint(_ => Task.CompletedTask,
            RoutePatternFactory.Parse("api/auth/login"), 0,
            new EndpointMetadataCollection(new AllowAnonymousAttribute(), new HttpMethodMetadata(["POST"])), "POST /api/auth/login")));
        _ = new RequireRolesAttribute(Role.Admin); // el atributo debe poder construirse
    }
}
