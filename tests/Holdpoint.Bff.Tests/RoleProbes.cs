using Holdpoint.Bff.Controllers;
using Holdpoint.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;

namespace Holdpoint.Bff.Tests;

/// <summary>Endpoints de sonda de un solo rol: solo existen en el proyecto de pruebas (spec 0.6.1).</summary>
[Route("test")]
public sealed class RoleProbeController : ControllerBase
{
    public const string ExecutedMarker = "operacion-ejecutada";

    [RequireRoles(Role.Admin)]
    [HttpGet("admin")]
    public IActionResult AdminOnly() => Ok(new { marker = ExecutedMarker });

    [RequireRoles(Role.Approver)]
    [HttpGet("approver")]
    public IActionResult ApproverOnly() => Ok(new { marker = ExecutedMarker });

    [RequireRoles(Role.Auditor)]
    [HttpGet("auditor")]
    public IActionResult AuditorOnly() => Ok(new { marker = ExecutedMarker });

    /// <summary>Devuelve los claims de rol de la sesión, para comprobar que están todos.</summary>
    [RequireRoles(Role.Admin, Role.Approver, Role.Auditor)]
    [HttpGet("claims")]
    public IActionResult Claims() => Ok(User.FindAll(System.Security.Claims.ClaimTypes.Role).Select(c => c.Value).ToArray());
}

/// <summary>Los cuatro usuarios de prueba de la spec, con contraseñas generadas al ejecutarse.</summary>
public sealed class RoleUsers
{
    public const string Admin = "admin";
    public const string Approver = "responsable";
    public const string Auditor = "auditor";
    public const string AllRoles = "todo";

    public string Password { get; } = "prueba-" + Guid.NewGuid().ToString("N");

    public IReadOnlyList<UserSpec> Specs =>
    [
        new(Admin, "Admin Prueba", Password, "Admin"),
        new(Approver, "Responsable Prueba", Password, "Approver"),
        new(Auditor, "Auditoría Prueba", Password, "Auditor"),
        new(AllRoles, "Todos Prueba", Password, "Admin,Approver,Auditor"),
    ];
}

internal static class RoleHarness
{
    /// <summary>bff en memoria con los cuatro usuarios y las sondas de rol como controllers extra.</summary>
    public static (WebApplicationFactory<Program> App, RoleUsers Users) CreateWithProbes()
    {
        var users = new RoleUsers();
        var factory = new BffFactory(users: users.Specs)
            .WithWebHostBuilder(b => b.ConfigureTestServices(services =>
                services.AddControllers().AddApplicationPart(typeof(RoleProbeController).Assembly)));
        return (factory, users);
    }

    public static async Task<string> LoginCookieAsync(HttpClient client, RoleUsers users, string username)
    {
        using var login = await Api.LoginAsync(client, username, users.Password);
        Xunit.Assert.Equal(System.Net.HttpStatusCode.OK, login.StatusCode);
        return Api.SessionCookie(login);
    }

    /// <summary>
    /// Comprobación de AC-1 para un endpoint: devuelve el motivo del fallo o null si cumple. Exige algún
    /// <see cref="IAuthorizeData"/> con <c>Roles</c> no vacío, o <see cref="IAllowAnonymous"/> solo en el login.
    /// </summary>
    public static string? CheckEndpoint(Endpoint endpoint)
    {
        var name = endpoint.DisplayName ?? "(sin nombre)";
        var isLogin = endpoint is RouteEndpoint { RoutePattern.RawText: "api/auth/login" }
            && endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("POST") == true;
        var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        if (anonymous)
        {
            return isLogin ? null : $"{name}: [AllowAnonymous] fuera del login";
        }
        if (isLogin)
        {
            return null;
        }
        var declared = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(a => a.Roles).Where(r => !string.IsNullOrWhiteSpace(r)).ToList();
        if (declared.Count == 0)
        {
            return $"{name}: no declara los roles que exige";
        }
        // Los claims llevan el número de Role («1»), así que cada elemento debe ser un número definido.
        var invalid = declared.SelectMany(r => r!.Split(',', StringSplitOptions.TrimEntries))
            .Where(r => !(int.TryParse(r, out var n) && Enum.IsDefined(typeof(Role), n))).ToList();
        return invalid.Count == 0 ? null : $"{name}: roles que no son números de Role ({string.Join(", ", invalid)})";
    }

    public static bool IsBffController(Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.Assembly == typeof(Program).Assembly;
}
