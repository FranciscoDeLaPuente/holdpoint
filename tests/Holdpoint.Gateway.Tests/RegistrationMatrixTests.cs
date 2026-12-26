using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.1, matriz I/O de la spec: las filas que no cubren AC-2 a AC-8.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegistrationMatrixTests(PostgresFixture db)
{
    private static string NewCredential() => "prueba-" + Guid.NewGuid().ToString("N");

    private static Task<HttpResponseMessage> PostRawAsync(HttpClient client, string json) =>
        client.PostAsync("/internal/servers", new StringContent(json, Encoding.UTF8, "application/json"));

    private async Task AssertNothingSavedAsync()
    {
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }

    [Theory]
    [InlineData("falta_name")]
    [InlineData("falta_url")]
    [InlineData("falta_credential")]
    [InlineData("name_de_101_caracteres")]
    [InlineData("url_de_2049_caracteres")]
    [InlineData("credential_de_4097_caracteres")]
    [InlineData("url_no_http_ftp")]
    [InlineData("url_relativa")]
    [InlineData("url_que_no_es_url")]
    public async Task Matriz_cuerpo_invalido_da_400_code_19_y_no_conecta_con_el_servidor(string caso)
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(tools: [new FakeTool("list_tasks", ReadOnly: true)]);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        var valid = new Dictionary<string, object?>
        {
            ["name"] = "Servidor",
            ["url"] = fake.Url.ToString(),
            ["credential"] = NewCredential(),
        };
        switch (caso)
        {
            case "falta_name": valid.Remove("name"); break;
            case "falta_url": valid.Remove("url"); break;
            case "falta_credential": valid.Remove("credential"); break;
            case "name_de_101_caracteres": valid["name"] = new string('a', 101); break;
            case "url_de_2049_caracteres":
                var baseUrl = fake.Url + "?x=";
                valid["url"] = baseUrl + new string('a', 2049 - baseUrl.Length);
                break;
            case "credential_de_4097_caracteres": valid["credential"] = new string('c', 4097); break;
            case "url_no_http_ftp": valid["url"] = "ftp://127.0.0.1/mcp"; break;
            case "url_relativa": valid["url"] = "/mcp"; break;
            case "url_que_no_es_url": valid["url"] = "esto no es una url"; break;
        }
        if (caso == "url_de_2049_caracteres") Assert.Equal(2049, ((string)valid["url"]!).Length);

        using var response = await PostRawAsync(client, JsonSerializer.Serialize(valid));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(19, (await GatewayFactory.JsonAsync(response)).GetProperty("code").GetInt32());
        lock (fake.Requests) Assert.Empty(fake.Requests);
        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData(500)]
    [InlineData(503)]
    [InlineData(404)]
    public async Task Matriz_servidor_con_http_5xx_o_404_da_422_code_2_con_reason_5_y_no_guarda_nada(int status)
    {
        await db.ResetAsync();
        await using var fake = await FakeMcpServer.StartAsync(behaviour: FakeMcpServer.Behaviour.AlwaysStatus, status: status);
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        using var response = await GatewayFactory.RegisterAsync(client, "Servidor", fake.Url.ToString(), NewCredential());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await GatewayFactory.JsonAsync(response);
        Assert.Equal(2, body.GetProperty("code").GetInt32());
        Assert.Equal(5, body.GetProperty("reason").GetInt32());
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Matriz_certificado_tls_invalido_da_422_code_2_con_reason_4_y_no_guarda_nada()
    {
        await db.ResetAsync();
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var cert = X509CertificateLoader.LoadPkcs12(generated.Export(X509ContentType.Pfx), null);

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0, l => l.UseHttps(cert)));
        await using var tls = builder.Build();
        tls.Run(async context =>
        {
            context.Response.StatusCode = 200;
            await context.Response.WriteAsync("{}");
        });
        await tls.StartAsync();
        var url = new Uri(new Uri(tls.Urls.First()), "/mcp");
        Assert.Equal("https", url.Scheme);

        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        using var response = await GatewayFactory.RegisterAsync(client, "Servidor", url.ToString(), NewCredential());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await GatewayFactory.JsonAsync(response);
        Assert.Equal(2, body.GetProperty("code").GetInt32());
        Assert.Equal(4, body.GetProperty("reason").GetInt32());
        await AssertNothingSavedAsync();
        await tls.StopAsync();
    }

    [Fact]
    public async Task Matriz_tools_list_con_un_nombre_repetido_da_409_code_5_y_no_guarda_nada()
    {
        await db.ResetAsync();

        // Servidor MCP mínimo a mano: el SDK no deja declarar dos herramientas con el mismo nombre.
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var server = builder.Build();
        server.Run(async context =>
        {
            using var doc = JsonDocument.Parse(await new StreamReader(context.Request.Body).ReadToEndAsync());
            var root = doc.RootElement;
            var method = root.GetProperty("method").GetString();
            if (!root.TryGetProperty("id", out var id))
            {
                context.Response.StatusCode = 202; // notificación
                return;
            }
            object result = method switch
            {
                "initialize" => new
                {
                    protocolVersion = root.GetProperty("params").GetProperty("protocolVersion").GetString(),
                    capabilities = new { tools = new { } },
                    serverInfo = new { name = "duplicado", version = "1.0.0" },
                },
                "tools/list" => new
                {
                    tools = new[]
                    {
                        new { name = "repetida", description = "a", inputSchema = new { type = "object" } },
                        new { name = "repetida", description = "b", inputSchema = new { type = "object" } },
                    },
                },
                _ => null!,
            };
            context.Response.ContentType = "application/json";
            if (result is null)
            {
                // Un servidor anterior a 2026-07-28 no conoce server/discover: Method not found.
                await context.Response.WriteAsync(JsonSerializer.Serialize(
                    new { jsonrpc = "2.0", id, error = new { code = -32601, message = "Method not found" } }));
                return;
            }
            await context.Response.WriteAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }));
        });
        await server.StartAsync();
        var url = new Uri(new Uri(server.Urls.First()), "/mcp");

        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        using var response = await GatewayFactory.RegisterAsync(client, "Servidor", url.ToString(), NewCredential());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(5, (await GatewayFactory.JsonAsync(response)).GetProperty("code").GetInt32());
        await AssertNothingSavedAsync();
        await server.StopAsync();
    }
}
