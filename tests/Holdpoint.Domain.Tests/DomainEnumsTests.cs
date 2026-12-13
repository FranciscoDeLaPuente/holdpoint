using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Holdpoint.Domain.Tests;

public class DomainEnumsTests
{
    private const string DomainNamespace = "Holdpoint.Domain";

    // Orden de declaración esperado: el de docs/modelo-datos.md y, al final, los de docs/api.md.
    private static readonly string[] EnumNames =
    [
        "Classification", "Policy", "PolicySource", "SessionKind", "Verdict", "CallOutcome",
        "HeldCallStatus", "SessionEventType", "ClassificationSource", "Role",
        "VerdictSkipReason", "CancellationCause", "ErrorCode", "ConnectionFailureReason",
    ];

    private static Assembly DomainAssembly() => Assembly.Load("Holdpoint.Domain");

    /// <summary>Lee la tabla (valor, nombre) que sigue al encabezado dado, en markdown.</summary>
    private static List<(int Value, string Name)> ReadTable(string markdown, string headingRegex, int nameColumn)
    {
        var lines = markdown.Split('\n');
        var start = Array.FindIndex(lines, l => Regex.IsMatch(l, headingRegex));
        Assert.True(start >= 0, $"No se encuentra el encabezado /{headingRegex}/ en el documento.");

        var rows = new List<(int, string)>();
        for (var i = start + 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (rows.Count > 0 && !line.StartsWith('|')) break;
            if (!line.StartsWith('|')) continue;
            var cells = line.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray();
            if (!int.TryParse(cells[0], out var value)) continue;
            rows.Add((value, cells[nameColumn].Trim('`')));
        }
        return rows;
    }

    private static Dictionary<string, List<(int Value, string Name)>> ExpectedFromDocs()
    {
        var modelo = RepoRoot.ReadText("docs", "modelo-datos.md");
        var api = RepoRoot.ReadText("docs", "api.md");

        var expected = new Dictionary<string, List<(int, string)>>();
        foreach (var name in EnumNames.Take(12))
        {
            expected[name] = ReadTable(modelo, $"^### `{name}`$", 1);
        }
        expected["ErrorCode"] = ReadTable(api, @"^\*\*`ErrorCode`\.\*\*", 1);
        expected["ConnectionFailureReason"] = ReadTable(api, @"^\*\*`ConnectionFailureReason`\.\*\*", 1);
        return expected;
    }

    [Fact]
    public void AC_2_EachEnumFromTheDocsExistsWithEveryNameAndNumber()
    {
        var assembly = DomainAssembly();
        var problems = new List<string>();

        // Los enumerados del documento y los del ensamblado son exactamente los esperados.
        var modeloLines = RepoRoot.ReadText("docs", "modelo-datos.md").Split('\n');
        var sectionStart = Array.FindIndex(modeloLines, l => l == "## Enumerados");
        Assert.True(sectionStart >= 0, "No se encuentra la sección ## Enumerados.");
        var documented = modeloLines.Skip(sectionStart + 1)
            .TakeWhile(l => !l.StartsWith("## "))
            .Select(l => Regex.Match(l, @"^### `(\w+)`$"))
            .Where(m => m.Success)
            .Select(m => m.Groups[1].Value)
            .ToList();
        Assert.Equal(EnumNames.Take(12), documented);

        var declared = assembly.GetTypes()
            .Where(t => t.IsEnum && t.IsPublic && t.Namespace == DomainNamespace)
            .Select(t => t.Name)
            .OrderBy(n => n, StringComparer.Ordinal);
        Assert.Equal(EnumNames.OrderBy(n => n, StringComparer.Ordinal), declared);

        foreach (var (enumName, rows) in ExpectedFromDocs())
        {
            Assert.NotEmpty(rows);
            var type = assembly.GetType($"{DomainNamespace}.{enumName}");
            if (type is null || !type.IsEnum)
            {
                problems.Add($"Falta el enumerado {DomainNamespace}.{enumName}");
                continue;
            }

            var actual = Enum.GetNames(type)
                .ToDictionary(n => n, n => Convert.ToInt32(Enum.Parse(type, n)));
            foreach (var (value, name) in rows)
            {
                if (!actual.TryGetValue(name, out var actualValue))
                    problems.Add($"{enumName}: falta el miembro {name} ({value})");
                else if (actualValue != value)
                    problems.Add($"{enumName}.{name}: vale {actualValue} y debería valer {value}");
            }
            foreach (var extra in actual.Keys.Except(rows.Select(r => r.Name)))
                problems.Add($"{enumName}: sobra el miembro {extra}");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    /// <summary>Genera el contenido de enums.ts por reflexión, con el formato de las Design Notes.</summary>
    private static string GenerateEnumsTs()
    {
        var assembly = DomainAssembly();
        var sb = new StringBuilder();
        sb.Append("// Generado desde Holdpoint.Domain (AD-9). No editar: HP_UPDATE_ENUMS=1 dotnet test\n");
        foreach (var type in assembly.GetTypes()
                     .Where(t => t.IsEnum && t.Namespace == DomainNamespace)
                     .OrderBy(t => Array.IndexOf(EnumNames, t.Name) is var i && i >= 0 ? i : int.MaxValue)
                     .ThenBy(t => t.Name, StringComparer.Ordinal))
        {
            var members = Enum.GetNames(type)
                .Select(n => (Name: n, Value: Convert.ToInt32(Enum.Parse(type, n))))
                .OrderBy(m => m.Value)
                .Select(m => $"{m.Name}: {m.Value}");
            sb.Append($"export const {type.Name} = {{ {string.Join(", ", members)} }} as const;\n");
            sb.Append($"export type {type.Name} = (typeof {type.Name})[keyof typeof {type.Name}];\n");
        }
        return sb.ToString();
    }

    [Fact]
    public void AC_3_EnumsTsMatchesWhatIsGeneratedByReflectionAndHpUpdateEnumsRewritesIt()
    {
        var generated = GenerateEnumsTs();
        var path = Path.Combine(RepoRoot.Find(), "src", "panel", "src", "domain", "enums.ts");

        // Debe haber enumerados que generar: sin ellos, el fichero no tendría nada que reflejar.
        Assert.Contains("export const ErrorCode", generated);

        if (Environment.GetEnvironmentVariable("HP_UPDATE_ENUMS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, generated, new UTF8Encoding(false));
        }

        Assert.True(File.Exists(path),
            "Falta src/panel/src/domain/enums.ts. Genéralo con HP_UPDATE_ENUMS=1 dotnet test");
        var current = File.ReadAllText(path).Replace("\r\n", "\n");
        Assert.True(current == generated,
            "src/panel/src/domain/enums.ts no coincide con Holdpoint.Domain. Reescríbelo con HP_UPDATE_ENUMS=1 dotnet test");
    }

    [Fact]
    public void AC_4_DomainAssemblyReferencesNoInfrastructure()
    {
        var assembly = DomainAssembly();

        // Guarda: se inspecciona el ensamblado real, con tipos, y no uno vacío.
        Assert.NotEmpty(assembly.GetTypes());

        string[] forbidden =
            ["Microsoft.AspNetCore", "Npgsql", "Dapper", "StackExchange.Redis", "ModelContextProtocol"];
        var offending = assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "")
            .Where(n => forbidden.Any(f => n.StartsWith(f, StringComparison.Ordinal)))
            .ToList();

        Assert.True(offending.Count == 0, "Referencias prohibidas: " + string.Join(", ", offending));
    }
}
