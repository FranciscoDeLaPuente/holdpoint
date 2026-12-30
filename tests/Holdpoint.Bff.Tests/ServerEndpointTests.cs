using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Holdpoint.Domain;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>
/// Historia 1.1 (spec 1.1.2): traducción de errores de la gateway (AC-2 a AC-6), plazo (AC-9), validación
/// (AC-10) y roles (AC-13), con el bff en memoria y un doble de la gateway que no toca la base.
/// </summary>
public class ServerEndpointTests
{
    private const string ServerUrl = "http://sample-server:8080/mcp";

    private static string Credential() => "prueba-" + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task AC2_a_AC6_el_bff_traduce_los_422_y_409_de_la_gateway_con_code_codeDesc_reason_y_reasonDesc()
    {
        var cases = new List<(int Status, ErrorCode Code, ConnectionFailureReason? Reason)>();
        foreach (var reason in new[]
        {
            ConnectionFailureReason.Timeout, ConnectionFailureReason.ConnectionRefused, ConnectionFailureReason.DnsFailure,
            ConnectionFailureReason.TlsFailure, ConnectionFailureReason.HttpError, ConnectionFailureReason.Other,
            ConnectionFailureReason.UnsupportedVersion,
        })
        {
            cases.Add((422, ErrorCode.ServerUnreachable, reason));
        }
        cases.Add((422, ErrorCode.NotAnMcpServer, ConnectionFailureReason.Protocol));
        cases.Add((422, ErrorCode.ServerCredentialRejected, null));
        cases.Add((409, ErrorCode.ServerNameTaken, null));
        cases.Add((409, ErrorCode.ToolConflict, null));

        var next = 0;
        await using var gateway = await FakeGateway.StartAsync((_, context) =>
        {
            var (status, code, reason) = cases[next++];
            return FakeGateway.Problem(context, status, code, reason);
        });
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        foreach (var (status, code, reason) in cases)
        {
            using var response = await ServerApi.PostAsync(client, cookie, ServerApi.Body("Gestor", ServerUrl, Credential()));

            var label = $"{status} {code} {reason}";
            Assert.True((int)response.StatusCode == status, label + $": estado {(int)response.StatusCode}");
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
            Assert.True(status == problem.GetProperty("status").GetInt32(), label);
            Assert.Equal((int)code, problem.GetProperty("code").GetInt32());
            Assert.Equal(FakeGateway.Snake(code.ToString()), problem.GetProperty("codeDesc").GetString());
            if (reason is { } r)
            {
                Assert.Equal((int)r, problem.GetProperty("reason").GetInt32());
                Assert.Equal(FakeGateway.Snake(r.ToString()), problem.GetProperty("reasonDesc").GetString());
            }
            else
            {
                Assert.False(problem.TryGetProperty("reason", out _), label + ": no debe llevar reason");
                Assert.False(problem.TryGetProperty("reasonDesc", out _), label + ": no debe llevar reasonDesc");
            }
        }
        Assert.Equal(cases.Count, gateway.Count);
    }

    [Fact]
    public async Task AC9_con_la_gateway_parada_o_sin_responder_en_el_plazo_responde_503_gateway_unavailable()
    {
        var users = new RoleUsers();

        // Puerto cerrado: se reserva uno libre y se suelta.
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var closedPort = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using (var env = new GatewayEnv($"http://127.0.0.1:{closedPort}"))
        {
            await using var app = new BffFactory(users: users.Specs);
            using var client = app.CreateApiClient();
            var cookie = await ServerApi.LoginAdminAsync(client, users);
            using var response = await ServerApi.PostAsync(client, cookie, ServerApi.Body("Gestor", ServerUrl, Credential()));
            await AssertGatewayUnavailable(response);
        }

        // Gateway que se cuelga: responde 503 al agotar el plazo de 1 s, mucho antes de que el doble termine (15 s).
        await using var hung = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using (var env = new GatewayEnv(hung.Url.ToString(), timeoutSeconds: 1))
        {
            await using var app = new BffFactory(users: users.Specs);
            using var client = app.CreateApiClient();
            var cookie = await ServerApi.LoginAdminAsync(client, users);
            var clock = Stopwatch.StartNew();
            using var response = await ServerApi.PostAsync(client, cookie, ServerApi.Body("Gestor", ServerUrl, Credential()));
            clock.Stop();
            await AssertGatewayUnavailable(response);
            Assert.True(clock.Elapsed >= TimeSpan.FromSeconds(0.9), $"respondió antes del plazo: {clock.Elapsed}");
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"respondió tarde: {clock.Elapsed}");
            Assert.Equal(1, hung.Count);
        }
    }

    private static async Task AssertGatewayUnavailable(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal((int)ErrorCode.GatewayUnavailable, problem.GetProperty("code").GetInt32());
        Assert.Equal("gateway_unavailable", problem.GetProperty("codeDesc").GetString());
    }

    [Fact]
    public async Task AC10_un_cuerpo_no_valido_da_400_invalid_request_sin_llamar_a_la_gateway_y_los_limites_exactos_si_pasan()
    {
        await using var gateway = await FakeGateway.StartAsync(
            (_, context) => FakeGateway.Problem(context, 422, ErrorCode.ServerUnreachable, ConnectionFailureReason.Timeout));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        string Json(object? name, object? url, object? credential, params string[] omit)
        {
            var fields = new Dictionary<string, object?> { ["name"] = name, ["url"] = url, ["credential"] = credential };
            foreach (var o in omit)
            {
                fields.Remove(o);
            }
            return JsonSerializer.Serialize(fields);
        }

        var shortUrl = "http://sample-server:8080/mcp";
        var invalid = new List<(string Label, string Body)>
        {
            ("JSON mal formado", "{ \"name\": "),
            ("sin name", Json(null, shortUrl, "c", "name")),
            ("sin url", Json("n", null, "c", "url")),
            ("name vacío", Json("", shortUrl, "c")),
            ("url vacía", Json("n", "", "c")),
            ("credential vacía", Json("n", shortUrl, "")),
            ("name solo espacios", Json("   ", shortUrl, "c")),
            ("name numérico", Json(5, shortUrl, "c")),
            ("url numérica", Json("n", 5, "c")),
            ("credential numérica", Json("n", shortUrl, 5)),
            ("name de 101", Json(new string('a', 101), shortUrl, "c")),
            ("url de 2049", Json("n", "http://x/" + new string('a', 2049 - 9), "c")),
            ("credential de 4097", Json("n", shortUrl, new string('a', 4097))),
        };
        foreach (var (label, body) in invalid)
        {
            using var response = await ServerApi.PostAsync(client, cookie, body);

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{label}: estado {(int)response.StatusCode}");
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal((int)ErrorCode.InvalidRequest, problem.GetProperty("code").GetInt32());
            Assert.Equal("invalid_request", problem.GetProperty("codeDesc").GetString());
        }
        Assert.Equal(0, gateway.Count);

        var boundaries = new[]
        {
            Json(new string('a', 100), shortUrl, "c"),
            Json("n", "http://x/" + new string('a', 2048 - 9), "c"),
            Json("n", shortUrl, new string('a', 4096)),
            // La credencial es opcional (#96): ausente y null también llegan a la gateway.
            Json("n", shortUrl, null, "credential"),
            Json("n", shortUrl, null),
        };
        for (var i = 0; i < boundaries.Length; i++)
        {
            using var response = await ServerApi.PostAsync(client, cookie, boundaries[i]);

            // Llega a la gateway, que responde 422: lo que importa es que el bff no lo rechazó.
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal(i + 1, gateway.Count);
        }
    }

    [Fact]
    public async Task AC13_un_Approver_o_un_Auditor_recibe_403_forbidden_en_POST_y_GET_sin_llamar_a_la_gateway()
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Hang(context));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();

        foreach (var user in new[] { RoleUsers.Approver, RoleUsers.Auditor })
        {
            var cookie = await ServerApi.LoginAdminAsync(client, users, user);
            using var post = await ServerApi.PostAsync(client, cookie, ServerApi.Body("Gestor", ServerUrl, Credential()));
            using var get = await ServerApi.GetAsync(client, cookie);

            foreach (var response in new[] { post, get })
            {
                Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{user}: estado {(int)response.StatusCode}");
                var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
                Assert.Equal((int)ErrorCode.Forbidden, problem.GetProperty("code").GetInt32());
            }
        }
        Assert.Equal(0, gateway.Count);
    }
}
