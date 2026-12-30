using System.Net;
using System.Text;
using System.Text.Json;
using Npgsql;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>#96 (spec 96), C-1, C-2, C-3, C-5 y C-6: registrar en la gateway un servidor sin credencial.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegistrationWithoutCredentialTests(PostgresFixture db)
{
    private static string NewCredential() => "prueba-" + Guid.NewGuid().ToString("N");

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, Dictionary<string, object?> body) =>
        client.PostAsync("/internal/servers", new StringContent(
            JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));

    private static Dictionary<string, object?> Body(string url, bool sendNull)
    {
        var body = new Dictionary<string, object?> { ["name"] = "Servidor", ["url"] = url };
        if (sendNull) body["credential"] = null;
        return body;
    }

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var conn = new NpgsqlConnection(db.AdminConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C1_sin_credential_o_con_null_registra_el_servidor_con_201_y_sus_herramientas(bool sendNull)
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await PostAsync(client, Body(fake.Url.ToString(), sendNull));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, await db.CountAsync("servers"));
        Assert.Equal(1, await db.CountAsync("tools"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C2_sin_credencial_ninguna_peticion_al_servidor_lleva_Authorization(bool sendNull)
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await PostAsync(client, Body(fake.Url.ToString(), sendNull));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        lock (fake.Requests)
        {
            Assert.Contains(fake.Requests, r => r.Method == "tools/list");
            Assert.All(fake.Requests, r => Assert.Equal("", r.Authorization));
        }
    }

    [Fact]
    public async Task C2_con_credencial_todas_las_peticiones_al_servidor_la_llevan_en_Authorization()
    {
        await db.ResetAsync();
        var credential = NewCredential();
        await using var fake = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await GatewayFactory.RegisterAsync(client, "Servidor", fake.Url.ToString(), credential);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        lock (fake.Requests)
        {
            Assert.Contains(fake.Requests, r => r.Method == "tools/list");
            Assert.All(fake.Requests, r => Assert.Equal("Bearer " + credential, r.Authorization));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task C3_sin_credencial_credential_encrypted_queda_a_null(bool sendNull)
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await PostAsync(client, Body(fake.Url.ToString(), sendNull));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(await ScalarAsync<bool>("SELECT credential_encrypted IS NULL FROM servers"));
    }

    [Theory]
    [InlineData("vacia")]
    [InlineData("solo_espacios")]
    [InlineData("tabulador")]
    [InlineData("con_espacio_en_medio")]
    [InlineData("no_ascii")]
    [InlineData("de_4097_caracteres")]
    public async Task C5_una_credencial_presente_pero_no_valida_sigue_dando_400_sin_conectar(string caso)
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        var credential = caso switch
        {
            "vacia" => "",
            "solo_espacios" => "   ",
            "tabulador" => "\t",
            "con_espacio_en_medio" => "ab cd",
            "no_ascii" => "contraseña",
            _ => new string('c', 4097),
        };

        using var response = await GatewayFactory.RegisterAsync(client, "Servidor", fake.Url.ToString(), credential);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(19, (await GatewayFactory.JsonAsync(response)).GetProperty("code").GetInt32());
        lock (fake.Requests) Assert.Empty(fake.Requests);
        Assert.Equal(0, await db.CountAsync("servers"));
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task C2_sin_credencial_un_servidor_que_responde_401_o_403_da_422_code_22_sin_reason_y_no_guarda_nada(int status)
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(behaviour: FakeMcpServer.Behaviour.AlwaysStatus, status: status);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await PostAsync(client, Body(fake.Url.ToString(), sendNull: true));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await GatewayFactory.JsonAsync(response);
        Assert.Equal(22, problem.GetProperty("code").GetInt32());
        Assert.False(problem.TryGetProperty("reason", out _), "no debería llevar reason");
        lock (fake.Requests)
        {
            Assert.NotEmpty(fake.Requests);
            Assert.All(fake.Requests, r => Assert.Equal("", r.Authorization));
        }
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }
}
