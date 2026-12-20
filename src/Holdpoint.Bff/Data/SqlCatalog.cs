using System.Reflection;

namespace Holdpoint.Bff.Data;

/// <summary>
/// Catálogo de las consultas de db/queries/bff/, incrustadas en el ensamblado (AD-22).
/// El código pide cada consulta por el nombre literal del fichero, sin
/// extensión: la prueba de AC-11 busca esas llamadas en el código.
/// </summary>
public sealed class SqlCatalog
{
    private readonly Dictionary<string, string> _queries;

    private SqlCatalog(Dictionary<string, string> queries) => _queries = queries;

    /// <summary>Carga las consultas incrustadas en el ensamblado del bff.</summary>
    public static SqlCatalog LoadEmbedded()
    {
        var assembly = typeof(SqlCatalog).Assembly;
        var queries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".sql", StringComparison.Ordinal)))
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
            queries[Path.GetFileNameWithoutExtension(resource)] = reader.ReadToEnd();
        }
        return new SqlCatalog(queries);
    }

    /// <summary>Nombres de las consultas cargadas (el nombre del fichero sin extensión).</summary>
    public IReadOnlyCollection<string> Names => _queries.Keys;

    /// <summary>Devuelve el SQL de la consulta; lanza una excepción si el nombre no existe.</summary>
    public string Get(string name) =>
        _queries.TryGetValue(name, out var sql)
            ? sql
            : throw new KeyNotFoundException($"No existe la consulta «{name}» en db/queries/bff/.");
}
