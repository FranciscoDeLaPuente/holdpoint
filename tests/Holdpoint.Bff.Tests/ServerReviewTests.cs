using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Holdpoint.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 1.1 (spec 1.1.2), revisión: hallazgos #2 a #5 y la norma de idioma (salidas del sistema en inglés).</summary>
public class ServerReviewTests
{
    private static async Task<Dictionary<object, object>> GeneratedAsync()
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient();
        using var response = await client.GetAsync("/openapi/v1.yaml");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Yaml.Parse((await response.Content.ReadAsStringAsync()).Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task Revision_2_el_cuerpo_es_obligatorio_con_ref_directo_sin_descripcion_de_cancellationToken_y_toolCount_es_integer()
    {
        var root = await GeneratedAsync();
        var post = Yaml.Map(Yaml.Map(Yaml.Map(root, "paths"), "/api/servers"), "post");
        var body = Yaml.Map(post, "requestBody");

        Assert.Equal("true", body.GetValueOrDefault("required"));
        var json = Yaml.Map(Yaml.Map(body, "content"), "application/json");
        var schema = Yaml.Map(json, "schema");
        Assert.False(schema.ContainsKey("oneOf"), "el esquema del cuerpo no debe ser un oneOf con null");
        Assert.Equal("#/components/schemas/RegisterServerRequest", Yaml.Scalar(schema, "$ref"));
        var description = Yaml.Scalar(body, "description") ?? "";
        Assert.DoesNotContain("cancellation", description, StringComparison.OrdinalIgnoreCase);

        var summary = Yaml.Map(Yaml.Map(Yaml.Map(root, "components"), "schemas"), "ServerSummary");
        var toolCount = Yaml.Map(Yaml.Map(summary, "properties"), "toolCount");
        Assert.Equal("integer", Yaml.Scalar(toolCount, "type"));
    }

    private static async Task<HttpResponseMessage> PostWithoutGatewayAsync(string? url)
    {
        Environment.SetEnvironmentVariable("HP_SERVICE_KEY", null);
        Environment.SetEnvironmentVariable("HP_BFF_GATEWAY_TIMEOUT_SECONDS", null);
        Environment.SetEnvironmentVariable("HP_GATEWAY_INTERNAL_URL", url);
        try
        {
            var users = new RoleUsers();
            await using var app = new BffFactory(users: users.Specs);
            using var client = app.CreateApiClient();
            var cookie = await ServerApi.LoginAdminAsync(client, users);
            return await ServerApi.PostAsync(client, cookie,
                ServerApi.Body("Gestor", "http://sample-server:8080/mcp", "prueba-" + Guid.NewGuid().ToString("N")));
        }
        finally
        {
            Environment.SetEnvironmentVariable("HP_GATEWAY_INTERNAL_URL", null);
        }
    }

    [Fact]
    public async Task Revision_3_sin_la_configuracion_de_la_gateway_o_con_solo_la_url_el_alta_da_503_gateway_unavailable()
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Created(context, Guid.NewGuid()));
        foreach (var url in new string?[] { null, gateway.Url.ToString() })
        {
            using var response = await PostWithoutGatewayAsync(url);

            Assert.True(response.StatusCode == HttpStatusCode.ServiceUnavailable, $"url={url ?? "(ninguna)"}: estado {(int)response.StatusCode}");
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal((int)ErrorCode.GatewayUnavailable, problem.GetProperty("code").GetInt32());
        }
        Assert.Equal(0, gateway.Count); // sin la clave de servicio no se llama a la gateway
    }

    [Fact]
    public async Task Revision_4_sin_HP_BFF_GATEWAY_TIMEOUT_SECONDS_el_cliente_de_la_gateway_espera_30_segundos()
    {
        Environment.SetEnvironmentVariable("HP_BFF_GATEWAY_TIMEOUT_SECONDS", null);
        Environment.SetEnvironmentVariable("HP_GATEWAY_INTERNAL_URL", "http://127.0.0.1:9");
        try
        {
            await using var app = new BffFactory();
            using var client = app.CreateApiClient(); // arranca el host
            var factory = app.Services.GetRequiredService<IHttpClientFactory>();
            using var gatewayClient = factory.CreateClient("GatewayClient");

            // Si el nombre no fuera el del cliente de la gateway, no tendría su URL base.
            Assert.Equal("http://127.0.0.1:9/", gatewayClient.BaseAddress?.ToString());
            Assert.Equal(TimeSpan.FromSeconds(30), gatewayClient.Timeout);
        }
        finally
        {
            Environment.SetEnvironmentVariable("HP_GATEWAY_INTERNAL_URL", null);
        }
    }

    [Fact]
    public async Task Revision_5_un_Content_Type_que_no_es_json_da_400_invalid_request_sin_llamar_a_la_gateway()
    {
        await using var gateway = await FakeGateway.StartAsync((_, context) => FakeGateway.Created(context, Guid.NewGuid()));
        using var env = new GatewayEnv(gateway.Url.ToString());
        var users = new RoleUsers();
        await using var app = new BffFactory(users: users.Specs);
        using var client = app.CreateApiClient();
        var cookie = await ServerApi.LoginAdminAsync(client, users);
        var json = ServerApi.Body("Gestor", "http://sample-server:8080/mcp", "prueba-" + Guid.NewGuid().ToString("N"));

        var contents = new (string Label, HttpContent Content)[]
        {
            ("text/plain", new StringContent(json, Encoding.UTF8, "text/plain")),
            ("sin Content-Type", new ByteArrayContent(Encoding.UTF8.GetBytes(json))),
        };
        foreach (var (label, content) in contents)
        {
            var request = Api.WithCookie(HttpMethod.Post, "/api/servers", cookie);
            request.Content = content;
            using var response = await client.SendAsync(request);

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{label}: estado {(int)response.StatusCode}");
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
            Assert.Equal((int)ErrorCode.InvalidRequest, problem.GetProperty("code").GetInt32());
        }
        Assert.Equal(0, gateway.Count);
    }

    [Fact]
    public void Idioma_ningun_literal_de_src_Bff_contiene_caracteres_del_castellano()
    {
        var offenders = SpanishLiterals.Find(Path.Combine(RepoRoot.Find(), "src", "Holdpoint.Bff"));
        Assert.True(offenders.Count == 0, "Literales en castellano:\n" + string.Join("\n", offenders));
    }

    [Fact]
    public async Task Idioma_el_documento_openapi_generado_no_contiene_caracteres_del_castellano()
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient();
        var text = await client.GetStringAsync("/openapi/v1.yaml");
        var lines = text.Split('\n')
            .Select((l, i) => (Line: i + 1, Text: l))
            .Where(l => SpanishLiterals.Spanish.IsMatch(l.Text))
            .Select(l => $"línea {l.Line}: {l.Text.Trim()}")
            .ToList();
        Assert.True(lines.Count == 0, "El OpenAPI generado tiene texto en castellano:\n" + string.Join("\n", lines.Take(30)));
    }
}

/// <summary>Barrido de literales de cadena de C# (sin comentarios) con caracteres propios del castellano.</summary>
internal static class SpanishLiterals
{
    public static readonly Regex Spanish = new("[áéíóúñüÁÉÍÓÚÑÜ¿¡]", RegexOptions.Compiled);

    public static List<string> Find(string directory)
    {
        var result = new List<string>();
        foreach (var file in Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(directory, file);
            if (relative.StartsWith("bin" + Path.DirectorySeparatorChar) || relative.StartsWith("obj" + Path.DirectorySeparatorChar))
            {
                continue;
            }
            foreach (var (line, literal) in Literals(File.ReadAllText(file)))
            {
                if (Spanish.IsMatch(literal))
                {
                    result.Add($"{relative}:{line}: {literal.Trim()}");
                }
            }
        }
        return result;
    }

    private static IEnumerable<(int Line, string Text)> Literals(string source)
    {
        var line = 1;
        for (var i = 0; i < source.Length;)
        {
            var c = source[i];
            if (c == '\n') { line++; i++; continue; }
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                while (i < source.Length && source[i] != '\n') i++;
                continue;
            }
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
            {
                var end = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                end = end < 0 ? source.Length : end + 2;
                line += source[i..end].Count(ch => ch == '\n');
                i = end;
                continue;
            }
            if (c == '\'')
            {
                // Literal de carácter: '\'' o 'x'.
                i += i + 1 < source.Length && source[i + 1] == '\\' ? 4 : 3;
                continue;
            }
            if (c == '"' || ((c == '@' || c == '$') && IsStringStart(source, i)))
            {
                var start = line;
                var j = i;
                var verbatim = false;
                while (source[j] != '"') { verbatim |= source[j] == '@'; j++; }
                if (source.AsSpan(j).StartsWith("\"\"\""))
                {
                    var quotes = 0;
                    while (source[j + quotes] == '"') quotes++;
                    var end = source.IndexOf(new string('"', quotes), j + quotes, StringComparison.Ordinal);
                    end = end < 0 ? source.Length : end;
                    var text = source[(j + quotes)..end];
                    line += text.Count(ch => ch == '\n');
                    yield return (start, text);
                    i = Math.Min(source.Length, end + quotes);
                    continue;
                }
                var sb = new StringBuilder();
                j++;
                while (j < source.Length)
                {
                    if (source[j] == '\\' && !verbatim) { sb.Append(source[j]).Append(source[j + 1]); j += 2; continue; }
                    if (source[j] == '"')
                    {
                        if (verbatim && j + 1 < source.Length && source[j + 1] == '"') { sb.Append('"'); j += 2; continue; }
                        break;
                    }
                    if (source[j] == '\n') line++;
                    sb.Append(source[j]);
                    j++;
                }
                yield return (start, sb.ToString());
                i = j + 1;
                continue;
            }
            i++;
        }
    }

    private static bool IsStringStart(string source, int i)
    {
        var j = i;
        while (j < source.Length && (source[j] == '@' || source[j] == '$')) j++;
        return j < source.Length && source[j] == '"';
    }
}
