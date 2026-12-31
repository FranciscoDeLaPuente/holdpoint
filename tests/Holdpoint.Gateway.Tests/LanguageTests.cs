using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.1 (spec 1.1.2), revisión: las salidas del sistema de la gateway van en inglés.</summary>
public class LanguageTests
{
    [Fact]
    public void Idioma_ningun_literal_de_src_Gateway_contiene_caracteres_del_castellano()
    {
        var offenders = SpanishLiterals.Find(Path.Combine(RepoRoot.Find(), "src", "Holdpoint.Gateway"));
        Assert.True(offenders.Count == 0, "Literales en castellano:\n" + string.Join("\n", offenders));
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
