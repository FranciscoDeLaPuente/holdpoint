using System.Net;
using System.Text.Json;
using Holdpoint.Data.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>
/// #96 (spec 96), C-1, C-4 y C-5: el alta sin credencial en el bff, con PostgreSQL 18 real y un doble de la
/// gateway que inserta la fila como lo haría ella.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ServerWithoutCredentialTests : IAsyncLifetime
{
    private const string ServerUrl = "http://sample-server:8080/mcp";

    private static readonly string GatewayPassword = "prueba-" + Guid.NewGuid().ToString("N");
    private static readonly string BffPassword = "prueba-" + Guid.NewGuid().ToString("N");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    private string AdminConnection => _postgres.GetConnectionString();

    private BffDatabase Database => new(
        $"{_postgres.Hostname}:{_postgres.GetMappedPublicPort(5432)}",
        new NpgsqlConnectionStringBuilder(AdminConnection).Database!, BffPassword);

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        Migrator.Run(AdminConnection, new Dictionary<string, string>
        {
            ["HP_GATEWAY_DB_PASSWORD"] = GatewayPassword,
            ["HP_BFF_DB_PASSWORD"] = BffPassword,
        });
    }

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    private async Task<Guid> InsertAsync(bool withCredential)
    {
        var id = Guid.CreateVersion7();
        await using var conn = new NpgsqlConnection(AdminConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "INSERT INTO servers (id, name, url, credential_encrypted, tools_read_at) VALUES (@id, 'Servidor', @url, " +
            (withCredential ? "'\\x01'::bytea" : "NULL") + ", clock_timestamp())", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("url", ServerUrl);
        await cmd.ExecuteNonQueryAsync();
        return id;
    }

    /// <summary>Da de alta por el bff; el doble de la gateway guarda la fila con o sin credencial.</summary>
    private async Task<(HttpStatusCode Status, string Text, IReadOnlyList<GatewayRequest> Forwarded)> RegisterAsync(
        string body, bool rowWithCredential)
    {
        await using var gateway = await FakeGateway.StartAsync(async (_, context) =>
            await FakeGateway.Created(context, await InsertAsync(rowWithCredential)));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(Database, users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);

        using var response = await ServerApi.PostAsync(client, cookie, body);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(), gateway.Requests.ToList());
    }

    private static void AssertNoCredentialField(JsonElement server) => Assert.All(server.EnumerateObject(), p => Assert.True(
        p.Name == "hasCredential" || !p.Name.Contains("credential", StringComparison.OrdinalIgnoreCase),
        $"campo con la credencial: {p.Name}"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C1_sin_credential_o_con_null_responde_201_con_hasCredential_false_y_no_inventa_una_al_reenviar(bool sendNull)
    {
        var body = sendNull
            ? JsonSerializer.Serialize(new { name = "Servidor", url = ServerUrl, credential = (string?)null })
            : JsonSerializer.Serialize(new { name = "Servidor", url = ServerUrl });

        var (status, text, forwarded) = await RegisterAsync(body, rowWithCredential: false);

        Assert.True(status == HttpStatusCode.Created, $"estado {(int)status}: {text}");
        var server = JsonDocument.Parse(text).RootElement;
        Assert.False(server.GetProperty("hasCredential").GetBoolean());
        AssertNoCredentialField(server);
        var sent = JsonDocument.Parse(Assert.Single(forwarded).Body).RootElement;
        Assert.True(
            !sent.TryGetProperty("credential", out var credential) || credential.ValueKind == JsonValueKind.Null,
            "el bff no debe reenviar una credencial que no ha recibido");
    }

    // La fila cruzada comprueba que hasCredential sale de la base y no del cuerpo de la petición.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task C4_hasCredential_del_alta_sale_de_la_fila_y_la_respuesta_no_lleva_la_credencial(
        bool sendCredential, bool rowWithCredential)
    {
        var secret = "prueba-" + Guid.NewGuid().ToString("N");
        var body = sendCredential
            ? ServerApi.Body("Servidor", ServerUrl, secret)
            : JsonSerializer.Serialize(new { name = "Servidor", url = ServerUrl });

        var (status, text, _) = await RegisterAsync(body, rowWithCredential);

        Assert.True(status == HttpStatusCode.Created, $"estado {(int)status}: {text}");
        var server = JsonDocument.Parse(text).RootElement;
        Assert.Equal(rowWithCredential, server.GetProperty("hasCredential").GetBoolean());
        AssertNoCredentialField(server);
        Assert.DoesNotContain(secret, text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task C5_una_credencial_vacia_o_solo_con_espacios_sigue_dando_400_sin_llamar_a_la_gateway(string credential)
    {
        var (status, text, forwarded) = await RegisterAsync(
            ServerApi.Body("Servidor", ServerUrl, credential), rowWithCredential: false);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(19, JsonDocument.Parse(text).RootElement.GetProperty("code").GetInt32());
        Assert.Empty(forwarded);
    }
}
