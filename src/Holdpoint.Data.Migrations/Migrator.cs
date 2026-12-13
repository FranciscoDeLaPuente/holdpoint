using DbUp;

namespace Holdpoint.Data.Migrations;

/// <summary>Aplica las migraciones incrustadas de db/migrations/ con DbUp.</summary>
public static class Migrator
{
    /// <summary>Variables de DbUp que las migraciones exigen (contraseñas de los roles).</summary>
    public static readonly IReadOnlyList<string> RequiredVariables = ["HP_GATEWAY_DB_PASSWORD", "HP_BFF_DB_PASSWORD"];

    /// <summary>
    /// Aplica las migraciones pendientes con las variables de DbUp dadas y devuelve los nombres de
    /// las que ha aplicado en esta ejecución. Lanza una excepción si algo falla.
    /// </summary>
    public static IReadOnlyList<string> Run(string connectionString, IReadOnlyDictionary<string, string> variables)
    {
        foreach (var name in RequiredVariables)
        {
            if (!variables.TryGetValue(name, out var value) || string.IsNullOrEmpty(value))
            {
                throw new InvalidOperationException($"Falta la variable {name}.");
            }
        }

        var result = DeployChanges.To
            .PostgresqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(typeof(Migrator).Assembly, name => name.EndsWith(".sql", StringComparison.Ordinal))
            .WithVariables(variables.ToDictionary(p => p.Key, p => p.Value.Replace("'", "''")))
            .WithTransactionPerScript()
            .JournalToPostgresqlTable("public", "schema_versions")
            .LogToConsole()
            .Build()
            .PerformUpgrade();

        if (!result.Successful)
        {
            throw new InvalidOperationException("La migración ha fallado: " + result.Error?.Message, result.Error);
        }

        return result.Scripts.Select(s => s.Name).ToList();
    }
}
