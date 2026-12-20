using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

namespace Holdpoint.SampleServer.Tests;

/// <summary>Servidor de ejemplo en memoria, con un token generado al ejecutarse (nunca escrito en el código).</summary>
public sealed class SampleServerFactory : WebApplicationFactory<Program>
{
    public string Token { get; } = "prueba-" + Guid.NewGuid().ToString("N");

    public SampleServerFactory()
    {
        // El proceso lee el token de su entorno, igual que en el contenedor.
        Environment.SetEnvironmentVariable("HP_SAMPLE_SERVER_TOKEN", Token);
    }

    public async Task<McpClient> ConnectAsync(string? token = null)
    {
        var http = CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token ?? Token);
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(http.BaseAddress!, "/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            http,
            ownsHttpClient: false);
        return await McpClient.CreateAsync(transport);
    }
}

public class SampleServerTests
{
    private static readonly string[] ExpectedTools =
        ["list_tasks", "create_task", "edit_task", "archive_task", "delete_task"];

    private static JsonElement TextJson(CallToolResult result)
    {
        Assert.NotEqual(true, result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<JsonElement> ListAsync(McpClient client) =>
        TextJson(await client.CallToolAsync("list_tasks", new Dictionary<string, object?>()));

    [Fact]
    public async Task AC1_tools_list_devuelve_las_cinco_herramientas_con_sus_anotaciones_y_descripciones_en_espanol()
    {
        await using var app = new SampleServerFactory();
        await using var client = await app.ConnectAsync();

        var tools = (await client.ListToolsAsync()).Select(t => t.ProtocolTool).ToDictionary(t => t.Name);

        Assert.Equal(ExpectedTools.Order(), tools.Keys.Order());

        Assert.Equal(true, tools["list_tasks"].Annotations?.ReadOnlyHint);

        Assert.Equal(false, tools["create_task"].Annotations?.ReadOnlyHint);
        Assert.Equal(false, tools["create_task"].Annotations?.DestructiveHint);

        Assert.Null(tools["edit_task"].Annotations);

        foreach (var name in new[] { "archive_task", "delete_task" })
        {
            Assert.Equal(false, tools[name].Annotations?.ReadOnlyHint);
            Assert.Equal(true, tools[name].Annotations?.DestructiveHint);
        }

        // Descripciones en español: no vacías y con alguna palabra propia del idioma.
        foreach (var tool in tools.Values)
        {
            Assert.False(string.IsNullOrWhiteSpace(tool.Description), $"{tool.Name} sin descripción");
            Assert.Matches(@"\b(la|las|el|los|de|una|un|tarea|tareas)\b", tool.Description!.ToLowerInvariant());

            // Las descripciones de los parámetros del esquema, también en español.
            if (tool.InputSchema.TryGetProperty("properties", out var properties))
                foreach (var property in properties.EnumerateObject())
                {
                    Assert.True(property.Value.TryGetProperty("description", out var description),
                        $"{tool.Name}.{property.Name} sin descripción");
                    Assert.False(string.IsNullOrWhiteSpace(description.GetString()),
                        $"{tool.Name}.{property.Name} con descripción vacía");
                    Assert.Matches(@"\b(la|las|el|los|de|del|en|una|un|tarea|tareas|título|fecha|límite|identificador)\b",
                        description.GetString()!.ToLowerInvariant());
                }
        }
    }

    [Fact]
    public async Task AC2_list_tasks_devuelve_entre_8_y_12_tareas_con_al_menos_dos_pares_de_titulos_duplicados()
    {
        await using var app = new SampleServerFactory();
        await using var client = await app.ConnectAsync();

        var tasks = (await ListAsync(client)).EnumerateArray().ToList();

        Assert.InRange(tasks.Count, 8, 12);
        var duplicatedTitles = tasks
            .GroupBy(t => t.GetProperty("title").GetString())
            .Count(g => g.Count() >= 2);
        Assert.True(duplicatedTitles >= 2, $"Solo hay {duplicatedTitles} títulos duplicados.");
    }

    [Fact]
    public async Task AC3_una_peticion_a_mcp_sin_bearer_valido_responde_401()
    {
        await using var app = new SampleServerFactory();
        using var http = app.CreateClient();
        const string body = """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""";

        async Task<HttpStatusCode> PostAsync(AuthenticationHeaderValue? auth)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
            request.Headers.Authorization = auth;
            using var response = await http.SendAsync(request);
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await PostAsync(null));
        Assert.Equal(HttpStatusCode.Unauthorized, await PostAsync(new("Bearer", "otro-token")));
        Assert.Equal(HttpStatusCode.Unauthorized,
            await PostAsync(new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"usuario:{app.Token}")))));
    }

    [Fact]
    public async Task AC4_create_edit_archive_y_delete_cambian_las_tareas_y_list_tasks_lo_refleja()
    {
        await using var app = new SampleServerFactory();
        await using var client = await app.ConnectAsync();
        var initial = (await ListAsync(client)).GetArrayLength();

        // create_task
        var created = TextJson(await client.CallToolAsync("create_task",
            new Dictionary<string, object?> { ["title"] = "Tarea de prueba AC-4" }));
        var id = created.GetProperty("id").GetInt32();
        var afterCreate = (await ListAsync(client)).EnumerateArray().ToList();
        Assert.Equal(initial + 1, afterCreate.Count);
        Assert.Contains(afterCreate, t => t.GetProperty("id").GetInt32() == id
            && t.GetProperty("title").GetString() == "Tarea de prueba AC-4");

        // edit_task con due_date
        TextJson(await client.CallToolAsync("edit_task",
            new Dictionary<string, object?> { ["id"] = id, ["due_date"] = "2026-12-20" }));
        var edited = (await ListAsync(client)).EnumerateArray().Single(t => t.GetProperty("id").GetInt32() == id);
        Assert.Equal("2026-12-20", edited.GetProperty("due_date").GetString());

        // archive_task
        TextJson(await client.CallToolAsync("archive_task", new Dictionary<string, object?> { ["id"] = id }));
        var archived = (await ListAsync(client)).EnumerateArray().Single(t => t.GetProperty("id").GetInt32() == id);
        Assert.True(archived.GetProperty("archived").GetBoolean());

        // delete_task
        TextJson(await client.CallToolAsync("delete_task", new Dictionary<string, object?> { ["id"] = id }));
        var afterDelete = (await ListAsync(client)).EnumerateArray().ToList();
        Assert.Equal(initial, afterDelete.Count);
        Assert.DoesNotContain(afterDelete, t => t.GetProperty("id").GetInt32() == id);
    }
}
