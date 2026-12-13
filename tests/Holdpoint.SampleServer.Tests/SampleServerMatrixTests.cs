using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

// Las fábricas fijan HP_SAMPLE_SERVER_TOKEN como variable de entorno del proceso: sin paralelismo
// entre pruebas, ninguna pisa el token de otra ni ve el entorno que deja la de arranque sin token.
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]

namespace Holdpoint.SampleServer.Tests;

/// <summary>Servidor de ejemplo sin tocar el entorno: arranca con el valor que ya tenga el proceso.</summary>
internal sealed class NoTokenFactory : WebApplicationFactory<Program>;

public class SampleServerMatrixTests
{
    private const int UnknownId = 987654;

    private static async Task<string> ListRawAsync(McpClient client)
    {
        var result = await client.CallToolAsync("list_tasks", new Dictionary<string, object?>());
        return Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
    }

    [Theory]
    [InlineData("edit_task")]
    [InlineData("archive_task")]
    [InlineData("delete_task")]
    public async Task Matrix_tarea_que_no_existe_devuelve_error_y_no_cambia_las_tareas(string tool)
    {
        await using var app = new SampleServerFactory();
        await using var client = await app.ConnectAsync();
        var before = await ListRawAsync(client);

        var arguments = new Dictionary<string, object?> { ["id"] = UnknownId };
        if (tool == "edit_task") arguments["title"] = "No debería aplicarse";
        var result = await client.CallToolAsync(tool, arguments);

        Assert.Equal(true, result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Equal($"No existe la tarea {UnknownId}.", text);
        Assert.Equal(before, await ListRawAsync(client));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Matrix_arranque_sin_token_el_proceso_no_arranca(string token)
    {
        var previous = Environment.GetEnvironmentVariable("HP_SAMPLE_SERVER_TOKEN");
        Environment.SetEnvironmentVariable("HP_SAMPLE_SERVER_TOKEN", token);
        try
        {
            using var app = new NoTokenFactory();
            // Crear el cliente arranca el host: debe fallar al arrancar, no aceptar peticiones.
            var error = Record.Exception(() => app.CreateClient());
            Assert.NotNull(error);
            var invalid = error as InvalidOperationException ?? error.InnerException as InvalidOperationException;
            Assert.NotNull(invalid);
            Assert.Contains("HP_SAMPLE_SERVER_TOKEN", invalid.Message);
        }
        finally
        {
            Environment.SetEnvironmentVariable("HP_SAMPLE_SERVER_TOKEN", previous);
        }
    }

    private static async Task AssertRejectedAsync(string tool, Dictionary<string, object?> arguments, string? expectedMessage)
    {
        await using var app = new SampleServerFactory();
        await using var client = await app.ConnectAsync();
        var before = await ListRawAsync(client);

        var result = await client.CallToolAsync(tool, arguments);

        Assert.Equal(true, result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.False(string.IsNullOrWhiteSpace(text));
        if (expectedMessage is not null) Assert.Equal(expectedMessage, text);
        else Assert.Matches(@"\b(la|las|el|los|de|una|un|tarea|título|fecha|indica)\b", text.ToLowerInvariant());
        Assert.Equal(before, await ListRawAsync(client));
    }

    [Fact]
    public Task Matrix_create_task_con_title_vacio_devuelve_error_y_no_cambia_las_tareas() =>
        AssertRejectedAsync("create_task", new() { ["title"] = "" }, null);

    [Fact]
    public Task Matrix_create_task_con_due_date_mal_formada_devuelve_error_y_no_cambia_las_tareas() =>
        AssertRejectedAsync("create_task", new() { ["title"] = "Tarea", ["due_date"] = "20-12-2026" }, null);

    [Fact]
    public Task Matrix_edit_task_con_due_date_mal_formada_devuelve_error_y_no_cambia_las_tareas() =>
        AssertRejectedAsync("edit_task", new() { ["id"] = 1, ["due_date"] = "20-12-2026" }, null);

    [Fact]
    public Task Matrix_edit_task_sin_title_ni_due_date_devuelve_error_y_no_cambia_las_tareas() =>
        AssertRejectedAsync("edit_task", new() { ["id"] = 1 }, "Indica al menos title o due_date.");

    [Fact]
    public Task Matrix_edit_task_con_title_en_blanco_devuelve_error_y_no_cambia_las_tareas() =>
        AssertRejectedAsync("edit_task", new() { ["id"] = 1, ["title"] = "   " }, null);

    [Fact]
    public async Task Matrix_edit_task_con_title_nuevo_lo_cambia_y_list_tasks_lo_refleja()
    {
        await using var app = new SampleServerFactory();
        await using var client = await app.ConnectAsync();
        var first = System.Text.Json.JsonDocument.Parse(await ListRawAsync(client)).RootElement[0];
        var id = first.GetProperty("id").GetInt32();

        var result = await client.CallToolAsync("edit_task",
            new Dictionary<string, object?> { ["id"] = id, ["title"] = "Título nuevo" });

        Assert.NotEqual(true, result.IsError);
        var edited = System.Text.Json.JsonDocument.Parse(await ListRawAsync(client)).RootElement
            .EnumerateArray().Single(t => t.GetProperty("id").GetInt32() == id);
        Assert.Equal("Título nuevo", edited.GetProperty("title").GetString());
    }
}
