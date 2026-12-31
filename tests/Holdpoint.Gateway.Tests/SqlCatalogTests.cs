using System.Text;
using System.Text.RegularExpressions;
using Holdpoint.Gateway.Adapters;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.1, AC-15: sin SQL en el código y SqlCatalog igual a db/queries/gateway/ (AD-22). Sin E/S de red ni base.</summary>
public partial class SqlCatalogTests
{
    [GeneratedRegex(@"\bSELECT\s|\bINSERT\s+INTO\b|\bUPDATE\s|\bDELETE\s+FROM\b", RegexOptions.IgnoreCase)]
    private static partial Regex SqlKeyword();

    // Nombre de consulta pedido al catálogo: Get("nombre_en_snake_case").
    [GeneratedRegex("""\bGet\(\s*"([a-z0-9_]+)"\s*\)""")]
    private static partial Regex CatalogCall();

    private static IEnumerable<string> CSharpFiles(string dir) =>
        Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(part => part is "bin" or "obj" or "node_modules"));

    /// <summary>Contenido de los literales de cadena de un fichero C#, sin comentarios.</summary>
    private static IEnumerable<string> StringLiterals(string code)
    {
        var i = 0;
        while (i < code.Length)
        {
            var c = code[i];
            if (c == '/' && i + 1 < code.Length && code[i + 1] == '/')
            {
                while (i < code.Length && code[i] != '\n') i++;
                continue;
            }
            if (c == '/' && i + 1 < code.Length && code[i + 1] == '*')
            {
                var end = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? code.Length : end + 2;
                continue;
            }
            if (c == '\'')
            {
                i++;
                while (i < code.Length && code[i] != '\'')
                {
                    if (code[i] == '\\') i++;
                    i++;
                }
                i++;
                continue;
            }
            if (c == '"')
            {
                // Prefijos: @, $, $@, @$ (y $$ en las cadenas sin procesar).
                var verbatim = false;
                var p = i - 1;
                while (p >= 0 && (code[p] == '@' || code[p] == '$'))
                {
                    if (code[p] == '@') verbatim = true;
                    p--;
                }

                var quotes = 0;
                while (i + quotes < code.Length && code[i + quotes] == '"') quotes++;
                if (quotes >= 3)
                {
                    var delimiter = new string('"', quotes);
                    var start = i + quotes;
                    var end = code.IndexOf(delimiter, start, StringComparison.Ordinal);
                    if (end < 0) end = code.Length;
                    yield return code[start..end];
                    i = Math.Min(code.Length, end + quotes);
                    continue;
                }

                var sb = new StringBuilder();
                i++;
                while (i < code.Length)
                {
                    if (verbatim && code[i] == '"' && i + 1 < code.Length && code[i + 1] == '"')
                    {
                        sb.Append('"');
                        i += 2;
                        continue;
                    }
                    if (!verbatim && code[i] == '\\' && i + 1 < code.Length)
                    {
                        sb.Append(code[i + 1]);
                        i += 2;
                        continue;
                    }
                    if (code[i] == '"' || (!verbatim && code[i] == '\n')) break;
                    sb.Append(code[i]);
                    i++;
                }
                i++;
                yield return sb.ToString();
                continue;
            }
            i++;
        }
    }

    [Fact]
    public void AC15_sin_sql_en_los_literales_de_la_gateway_y_sqlcatalog_coincide_con_db_queries_gateway()
    {
        var root = RepoRoot.Find();

        // 1. Ningún literal de C# de la gateway contiene SQL.
        var offenders = new List<string>();
        foreach (var file in CSharpFiles(Path.Combine(root, "src", "Holdpoint.Gateway")))
        {
            foreach (var literal in StringLiterals(File.ReadAllText(file)))
            {
                if (SqlKeyword().IsMatch(literal))
                {
                    offenders.Add($"{Path.GetRelativePath(root, file)}: \"{literal.Trim()}\"");
                }
            }
        }
        Assert.True(offenders.Count == 0, "SQL en literales de C#:\n" + string.Join("\n", offenders));

        // 2. Las consultas de la gateway están en db/queries/gateway/, un fichero por consulta.
        var queriesDir = Path.Combine(root, "db", "queries", "gateway");
        Assert.True(Directory.Exists(queriesDir), "no existe db/queries/gateway/");
        var files = Directory.EnumerateFiles(queriesDir, "*.sql")
            .Select(f => Path.GetFileNameWithoutExtension(f)).ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(files);

        // 3. SqlCatalog carga exactamente esos ficheros.
        var catalog = SqlCatalog.LoadEmbedded();
        Assert.Equal(files.Order(StringComparer.Ordinal), catalog.Names.Order(StringComparer.Ordinal));
        foreach (var name in files)
        {
            var expected = File.ReadAllText(Path.Combine(queriesDir, name + ".sql")).ReplaceLineEndings().Trim();
            Assert.Equal(expected, catalog.Get(name).ReplaceLineEndings().Trim());
        }

        // 4. Cada fichero se usa en el código de la gateway, y cada nombre usado existe.
        var used = CSharpFiles(Path.Combine(root, "src", "Holdpoint.Gateway"))
            .SelectMany(f => CatalogCall().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);
        Assert.Empty(files.Except(used)); // ficheros que el código no usa
        Assert.Empty(used.Except(files)); // nombres que el código pide y no existen

        // 5. Pedir un nombre que no existe falla.
        var ex = Record.Exception(() => catalog.Get("consulta_que_no_existe"));
        Assert.NotNull(ex);
        Assert.IsNotType<NotImplementedException>(ex);
    }
}
