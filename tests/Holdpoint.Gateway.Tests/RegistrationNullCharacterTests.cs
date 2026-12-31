using System.Net;
using System.Text.Json;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Issue #90: el carácter nulo en el nombre o en la URL del alta es una petición no válida.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegistrationNullCharacterTests(PostgresFixture db)
{
    private static string NewCredential() => "prueba-" + Guid.NewGuid().ToString("N");

    private static void AssertInvalidRequest(JsonElement body) =>
        Assert.Equal(19, body.GetProperty("code").GetInt32());

    [Theory]
    [InlineData("en_medio_del_nombre", "Ser\0vidor", "")]
    [InlineData("al_final_del_nombre", "Servidor\0", "")]
    [InlineData("en_la_url", "Servidor", "\0x")]
    public async Task Issue90_caracter_nulo_da_400_code_19_sin_conectar_ni_guardar(string caso, string name, string urlSuffix)
    {
        Assert.NotEmpty(caso);
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await GatewayFactory.RegisterAsync(client, name, fake.Url + urlSuffix, NewCredential());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertInvalidRequest(await GatewayFactory.JsonAsync(response));
        lock (fake.Requests) Assert.Empty(fake.Requests);
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }
}
