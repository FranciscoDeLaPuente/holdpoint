using System.Net;
using System.Text.Json;
using Npgsql;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Issue #92: herramientas con datos que PostgreSQL no admite.</summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegistrationInvalidToolsTests(PostgresFixture db)
{
    private const string Schema = """{"type":"object"}""";

    /// <summary>JSON de una herramienta; el esquema y las anotaciones se copian tal cual, sin reinterpretarlos.</summary>
    private static string Tool(string name, string description = "Lista tareas.", string schema = Schema, string? annotations = null) =>
        $$"""{"name":{{JsonSerializer.Serialize(name)}},"description":{{JsonSerializer.Serialize(description)}},"inputSchema":{{schema}}"""
        + (annotations is null ? "" : $",\"annotations\":{annotations}") + "}";

    /// <summary>Servidor MCP falso (el de <see cref="RawMcpServer"/>) que declara esas herramientas.</summary>
    private static Task<RawMcpServer> ServerAsync(params string[] tools)
    {
        var list = JsonDocument.Parse($$"""{"tools":[{{string.Join(',', tools)}}]}""").RootElement.Clone();
        return RawMcpServer.StartAsync((method, _) => method switch
        {
            "initialize" => new RawMcpServer.Reply(Result: new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { tools = new { } },
                serverInfo = new { name = "falso", version = "1.0.0" },
            }),
            "tools/list" => new RawMcpServer.Reply(Result: list),
            _ => new RawMcpServer.Reply(Error: new { code = -32601, message = "Method not found" }),
        });
    }

    /// <summary>La herramienta defectuosa de cada caso.</summary>
    private static string Defective(string caso)
    {
        const string nul = "a\0b";
        var nulJson = JsonSerializer.Serialize(nul);
        return caso switch
        {
            "nulo_en_el_nombre" => Tool(nul),
            "nulo_en_la_descripcion" => Tool("mala", description: nul),
            "nulo_en_input_schema" => Tool("mala", schema: $$"""{"type":"object","description":{{nulJson}}}"""),
            "nulo_en_annotations_title" => Tool("mala", annotations: $$"""{"title":{{nulJson}}}"""),
            "numero_fuera_de_rango_en_input_schema" =>
                Tool("mala", schema: """{"type":"object","properties":{"n":{"type":"number","maximum":1e999999}}}"""),
            "nombre_de_9000_caracteres" => Tool(RandomName(9000)),
            _ => throw new ArgumentOutOfRangeException(nameof(caso), caso, null),
        };
    }

    /// <summary>Nombre poco compresible, con semilla fija, para que no quepa en el índice.</summary>
    private static string RandomName(int length)
    {
        const string alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var random = new Random(92);
        return new string([.. Enumerable.Range(0, length).Select(_ => alphabet[random.Next(alphabet.Length)])]);
    }

    private async Task<(HttpStatusCode Status, string Body)> RegisterAsync(HttpClient client, RawMcpServer server)
    {
        using var response = await GatewayFactory.RegisterAsync(
            client, "Servidor", server.Url.ToString(), "prueba-" + Guid.NewGuid().ToString("N"));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static void AssertNotAnMcpServer((HttpStatusCode Status, string Body) response)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.Status);
        var body = JsonDocument.Parse(response.Body).RootElement;
        Assert.Equal(3, body.GetProperty("code").GetInt32());
        Assert.Equal(6, body.GetProperty("reason").GetInt32());
    }

    private async Task AssertNothingSavedAsync()
    {
        Assert.Equal(0, await db.CountAsync("servers"));
        Assert.Equal(0, await db.CountAsync("tools"));
    }

    private async Task<string?> ScalarAsync(string sql)
    {
        await using var conn = new NpgsqlConnection(db.AdminConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        var value = await cmd.ExecuteScalarAsync();
        return value is null or DBNull ? null : Convert.ToString(value);
    }

    [Theory]
    [InlineData("nulo_en_el_nombre")]
    [InlineData("nulo_en_la_descripcion")]
    [InlineData("nulo_en_input_schema")]
    [InlineData("nulo_en_annotations_title")]
    [InlineData("numero_fuera_de_rango_en_input_schema")]
    [InlineData("nombre_de_9000_caracteres")]
    public async Task Issue92_herramienta_que_postgresql_no_admite_da_422_code_3_reason_6_sin_guardar_nada(string caso)
    {
        await db.ResetAsync();
        // La válida va delante: tampoco debe quedar.
        await using var server = await ServerAsync(Tool("valida"), Defective(caso));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        AssertNotAnMcpServer(await RegisterAsync(client, server));
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Issue92_acentos_emoji_y_saltos_de_linea_se_registran()
    {
        await db.ResetAsync();
        const string text = "Añade una canción 🚀\nsegunda línea\r\ntercera";
        var json = JsonSerializer.Serialize(text);
        await using var server = await ServerAsync(Tool(
            "buscar_canción", text,
            JsonSerializer.Serialize(new { type = "object", properties = new { título = new { type = "string", description = text } } }),
            $$"""{"title":{{json}},"readOnlyHint":true}"""));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        var (status, _) = await RegisterAsync(client, server);

        Assert.Equal(HttpStatusCode.Created, status);
        Assert.Equal("buscar_canción", await ScalarAsync("SELECT name FROM tools"));
        Assert.Equal(text, await ScalarAsync("SELECT description FROM tools"));
        Assert.Equal(text, await ScalarAsync("SELECT input_schema->'properties'->'título'->>'description' FROM tools"));
        Assert.Equal(text, await ScalarAsync("SELECT annotations->>'title' FROM tools"));
    }

    [Fact]
    public async Task Issue92_tras_un_alta_rechazada_el_mismo_nombre_admite_un_servidor_correcto()
    {
        await db.ResetAsync();
        await using var bad = await ServerAsync(Tool("valida"), Defective("nulo_en_la_descripcion"));
        await using var good = await ServerAsync(Tool("valida"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();
        AssertNotAnMcpServer(await RegisterAsync(client, bad));

        var (status, _) = await RegisterAsync(client, good);

        Assert.Equal(HttpStatusCode.Created, status);
        Assert.Equal(1, await db.CountAsync("servers"));
        Assert.Equal(1, await db.CountAsync("tools"));
    }

    [Fact]
    public async Task Issue92_un_error_de_postgresql_ajeno_a_los_datos_sigue_siendo_un_500_de_la_gateway()
    {
        await db.ResetAsync();
        await using var server = await ServerAsync(Tool("valida"));
        await using var app = new GatewayFactory(db);
        using var client = app.CreateInternalClient();

        // Sin permiso para insertar herramientas (SQLSTATE 42501). Se devuelve siempre: la base es compartida.
        await db.ExecuteAsync("REVOKE INSERT ON tools FROM hp_gateway");
        try
        {
            var (status, _) = await RegisterAsync(client, server);

            Assert.Equal(HttpStatusCode.InternalServerError, status);
            await AssertNothingSavedAsync();
        }
        finally
        {
            await db.ExecuteAsync("GRANT INSERT ON tools TO hp_gateway");
        }
    }
}
