using System.Net;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 1.1 (spec 1.1.2), AC-14: POST /api/servers del documento generado frente a docs/openapi-objetivo.yaml.</summary>
public class ServerContractTests
{
    private static async Task<Dictionary<object, object>> GeneratedAsync()
    {
        await using var app = new BffFactory();
        using var client = app.CreateApiClient();
        using var response = await client.GetAsync("/openapi/v1.yaml");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Yaml.Parse((await response.Content.ReadAsStringAsync()).Replace("\r\n", "\n"));
    }

    private static Dictionary<object, object> Target() =>
        Yaml.Parse(File.ReadAllText(Path.Combine(RepoRoot.Find(), "docs", "openapi-objetivo.yaml")).Replace("\r\n", "\n"));

    private static Dictionary<object, object> Operation(Dictionary<object, object> root) =>
        Yaml.Map(Yaml.Map(Yaml.Map(root, "paths"), "/api/servers"), "post");

    private static Dictionary<object, object> Schema(Dictionary<object, object> root, string name) =>
        Yaml.Map(Yaml.Map(Yaml.Map(root, "components"), "schemas"), name);

    /// <summary>Tipo base de una propiedad (sin «null»), o el nombre del esquema al que apunta con $ref.</summary>
    private static string Shape(Dictionary<object, object> property)
    {
        if (property.TryGetValue("$ref", out var reference))
        {
            return "ref:" + ((string)reference).Split('/').Last();
        }
        return property.GetValueOrDefault("type") switch
        {
            string single => single,
            List<object> many => string.Join("|", many.Cast<string>().Where(t => t != "null").Order()),
            _ => "?",
        };
    }

    private static void AssertSameSchema(
        Dictionary<object, object> generatedRoot, Dictionary<object, object> targetRoot, string name)
    {
        var generated = Yaml.Resolve(generatedRoot, Schema(generatedRoot, name));
        var target = Schema(targetRoot, name);

        Assert.Equal(Yaml.List(target, "required").Order().ToList(), Yaml.List(generated, "required").Order().ToList());
        var targetProperties = Yaml.Map(target, "properties");
        var generatedProperties = Yaml.Map(generated, "properties");
        Assert.Equal(targetProperties.Keys.Cast<string>().Order().ToList(), generatedProperties.Keys.Cast<string>().Order().ToList());
        foreach (var key in targetProperties.Keys.Cast<string>())
        {
            var t = (Dictionary<object, object>)targetProperties[key];
            var g = (Dictionary<object, object>)generatedProperties[key];
            Assert.True(Shape(t) == Shape(g), $"{name}.{key}: objetivo {Shape(t)}, generado {Shape(g)}");
            foreach (var limit in new[] { "minLength", "maxLength" })
            {
                Assert.True(
                    Convert.ToString(t.GetValueOrDefault(limit)) == Convert.ToString(g.GetValueOrDefault(limit)),
                    $"{name}.{key}.{limit}: objetivo {t.GetValueOrDefault(limit)}, generado {g.GetValueOrDefault(limit)}");
            }
        }
    }

    [Fact]
    public async Task AC14_POST_api_servers_coincide_con_el_objetivo_en_cuerpo_respuestas_y_esquemas_Server_y_Tool()
    {
        var generated = await GeneratedAsync();
        var target = Target();
        var generatedOperation = Operation(generated);
        var targetOperation = Operation(target);

        // Cuerpo: mismos campos, obligatorios y longitudes.
        var generatedBody = Yaml.Map(Yaml.Map(Yaml.Map(generatedOperation, "requestBody"), "content"), "application/json");
        Assert.NotNull(generatedBody);
        AssertSameSchema(generated, target, "RegisterServerRequest");

        // Respuestas: las mismas con los mismos tipos de contenido.
        var generatedResponses = Yaml.Map(generatedOperation, "responses");
        var targetResponses = Yaml.Map(targetOperation, "responses");
        foreach (var status in new[] { "201", "400", "401", "403", "409", "422", "503" })
        {
            Assert.True(generatedResponses.ContainsKey(status), $"Falta la respuesta {status}.");
            var expected = Yaml.Map(Yaml.Resolve(target, Yaml.Map(targetResponses, status)), "content").Keys.Cast<string>().Order().ToList();
            var actual = Yaml.Map(Yaml.Resolve(generated, Yaml.Map(generatedResponses, status)), "content").Keys.Cast<string>().Order().ToList();
            Assert.Equal(expected, actual);
        }

        // La 201 devuelve Server.
        var created = Yaml.Map(Yaml.Map(Yaml.Resolve(generated, Yaml.Map(generatedResponses, "201")), "content"), "application/json");
        Assert.Equal("#/components/schemas/Server", Yaml.Scalar(Yaml.Map(created, "schema"), "$ref"));

        AssertSameSchema(generated, target, "Server");
        AssertSameSchema(generated, target, "Tool");
    }
}
