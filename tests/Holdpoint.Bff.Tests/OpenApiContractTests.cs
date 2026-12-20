using System.Net;
using Holdpoint.Domain;
using Xunit;
using YamlDotNet.Serialization;

namespace Holdpoint.Bff.Tests;

/// <summary>
/// Historia 0.5, contrato OpenAPI del bff (AD-20): la prueba de contrato (AC-10b) y el contenido del
/// documento generado (AC-10d), con el bff en memoria en Development, donde existe /openapi/v1.yaml.
/// </summary>
public class OpenApiContractTests
{
    private const string DocumentPath = "/openapi/v1.yaml";
    private const string UpdateVariable = "HP_UPDATE_OPENAPI";

    private static async Task<string> GetGeneratedDocumentAsync()
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient();
        using var response = await client.GetAsync(DocumentPath);
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"El bff no sirve {DocumentPath} sin sesión en Development: responde {(int)response.StatusCode}.");
        return await response.Content.ReadAsStringAsync();
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n");

    /// <summary>Sin saltos de línea finales: la comparación no depende de ellos.</summary>
    private static string Comparable(string text) => Normalize(text).TrimEnd('\n');

    [Fact]
    public async Task AC10b_la_prueba_de_contrato_compara_el_documento_con_docs_openapi_yaml()
    {
        var generated = await GetGeneratedDocumentAsync();
        var file = Path.Combine(RepoRoot.Find(), "docs", "openapi.yaml");

        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            // Exactamente un salto de línea final.
            await File.WriteAllTextAsync(file, Comparable(generated) + "\n");
            return;
        }

        Assert.True(File.Exists(file), $"Falta docs/openapi.yaml. Genéralo con {UpdateVariable}=1 dotnet test");
        var committed = await File.ReadAllTextAsync(file);
        Assert.True(Comparable(committed) == Comparable(generated),
            $"docs/openapi.yaml no coincide con el documento que genera el bff. Reescríbelo con {UpdateVariable}=1 dotnet test");
    }

    [Fact]
    public async Task AC10d_el_documento_describe_el_acceso_con_enumerados_problemas_y_panelCookie()
    {
        var root = Yaml.Parse(Normalize(await GetGeneratedDocumentAsync()));

        // Los tres endpoints de acceso.
        var paths = Yaml.Map(root, "paths");
        var login = Yaml.Map(Yaml.Map(paths, "/api/auth/login"), "post");
        var logout = Yaml.Map(Yaml.Map(paths, "/api/auth/logout"), "post");
        var me = Yaml.Map(Yaml.Map(paths, "/api/auth/me"), "get");

        // roles: lista de Role, como enteros con los nombres de Domain.
        foreach (var operation in new[] { login, me })
        {
            var ok = Yaml.Map(Yaml.Map(Yaml.Map(Yaml.Map(operation, "responses"), "200"), "content"), "application/json");
            var user = Yaml.Resolve(root, Yaml.Map(ok, "schema"));
            var roles = Yaml.Resolve(root, Yaml.Map(Yaml.Map(user, "properties"), "roles"));
            Assert.Equal("array", Yaml.Scalar(roles, "type"));
            AssertDomainEnum<Role>(Yaml.Resolve(root, Yaml.Map(roles, "items")));
        }

        // Errores 400 y 401: application/problem+json con code (ErrorCode) y codeDesc.
        var errors = new List<(Dictionary<object, object> Operation, string Status)>
        {
            (login, "400"), (login, "401"), (logout, "401"), (me, "401"),
        };
        foreach (var (operation, status) in errors)
        {
            var responses = Yaml.Map(operation, "responses");
            Assert.True(responses.ContainsKey(status), $"Falta la respuesta {status}.");
            var content = Yaml.Map(Yaml.Map(responses, status), "content");
            Assert.True(content.ContainsKey("application/problem+json"),
                $"La respuesta {status} no es application/problem+json.");
            var problem = Yaml.Resolve(root, Yaml.Map(Yaml.Map(content, "application/problem+json"), "schema"));
            var properties = Yaml.Map(problem, "properties");
            AssertDomainEnum<ErrorCode>(Yaml.Resolve(root, Yaml.Map(properties, "code")));
            Assert.True(properties.ContainsKey("codeDesc"), $"El problema de {status} no tiene codeDesc.");
            var required = Yaml.List(problem, "required");
            Assert.Contains("code", required);
            Assert.Contains("codeDesc", required);
        }

        // panelCookie existe y solo me y logout lo exigen.
        var schemes = Yaml.Map(Yaml.Map(root, "components"), "securitySchemes");
        Assert.True(schemes.ContainsKey("panelCookie"), "No se declara el esquema de seguridad panelCookie.");
        var panelCookie = Yaml.Map(schemes, "panelCookie");
        Assert.Equal("cookie", Yaml.Scalar(panelCookie, "in"));
        Assert.Equal("hp_session", Yaml.Scalar(panelCookie, "name"));
        Assert.True(RequiresPanelCookie(root, me), "GET /api/auth/me no exige panelCookie.");
        Assert.True(RequiresPanelCookie(root, logout), "POST /api/auth/logout no exige panelCookie.");
        Assert.False(RequiresPanelCookie(root, login), "POST /api/auth/login no debe exigir panelCookie.");
    }

    [Fact]
    public async Task Fuera_de_Development_no_se_publica_el_documento_openapi()
    {
        await using var app = new BffFactory(environment: "Production");
        using var client = app.CreateApiClient();

        // Con sesión, para que la autorización no tape la ausencia de la ruta con un 401.
        using var login = await Api.LoginAsync(client, BffFactory.AllRolesUser, app.AllRolesPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var response = await client.SendAsync(
            Api.WithCookie(HttpMethod.Get, DocumentPath, Api.SessionCookie(login)));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>Seguridad efectiva: la de la operación o, si no la declara, la del documento.</summary>
    private static bool RequiresPanelCookie(Dictionary<object, object> root, Dictionary<object, object> operation)
    {
        var security = operation.TryGetValue("security", out var own) ? own : root.GetValueOrDefault("security");
        return security is List<object> requirements
            && requirements.OfType<Dictionary<object, object>>().Any(r => r.ContainsKey("panelCookie"));
    }

    /// <summary>Un enumerado de Domain: type integer, enum con sus valores y x-enum-varnames con sus nombres.</summary>
    private static void AssertDomainEnum<T>(Dictionary<object, object> schema) where T : struct, Enum
    {
        Assert.Equal("integer", Yaml.Scalar(schema, "type"));
        List<string?> values = Enum.GetValues<T>().Select(v => (string?)Convert.ToInt32(v).ToString()).ToList();
        List<string?> names = Enum.GetNames<T>().Select(n => (string?)n).ToList();
        Assert.Equal(values, Yaml.List(schema, "enum"));
        Assert.Equal(names, Yaml.List(schema, "x-enum-varnames"));
    }
}

/// <summary>Lectura mínima de YAML como mapas y listas, con resolución de $ref locales.</summary>
internal static class Yaml
{
    public static Dictionary<object, object> Parse(string text)
    {
        var parsed = new DeserializerBuilder().Build().Deserialize<object>(text);
        return Assert.IsType<Dictionary<object, object>>(parsed);
    }

    public static Dictionary<object, object> Map(Dictionary<object, object> node, string key)
    {
        Assert.True(node.ContainsKey(key), $"Falta «{key}» en el documento.");
        return Assert.IsType<Dictionary<object, object>>(node[key]);
    }

    public static string? Scalar(Dictionary<object, object> node, string key) =>
        node.TryGetValue(key, out var value) ? value as string : null;

    public static List<string?> List(Dictionary<object, object> node, string key)
    {
        Assert.True(node.ContainsKey(key), $"Falta «{key}» en el esquema.");
        return Assert.IsType<List<object>>(node[key]).Select(v => v as string).ToList();
    }

    /// <summary>Sigue los $ref locales (#/components/...) hasta el esquema real.</summary>
    public static Dictionary<object, object> Resolve(Dictionary<object, object> root, Dictionary<object, object> node)
    {
        for (var depth = 0; depth < 10 && node.TryGetValue("$ref", out var reference); depth++)
        {
            var target = root;
            foreach (var part in ((string)reference).TrimStart('#', '/').Split('/'))
            {
                target = Map(target, part.Replace("~1", "/").Replace("~0", "~"));
            }
            node = target;
        }
        return node;
    }
}
