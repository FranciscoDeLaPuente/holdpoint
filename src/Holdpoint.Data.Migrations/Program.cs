// Punto de entrada del contenedor `migrations`: lee las variables de entorno y llama a Migrator.Run.
using Holdpoint.Data.Migrations;
using Npgsql;

try
{
    var connectionString = new NpgsqlConnectionStringBuilder
    {
        Host = Environment.GetEnvironmentVariable("POSTGRES_HOST") ?? "postgres",
        Database = Environment.GetEnvironmentVariable("POSTGRES_DB"),
        Username = Environment.GetEnvironmentVariable("POSTGRES_USER"),
        Password = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD"),
    }.ConnectionString;

    var variables = Migrator.RequiredVariables.ToDictionary(
        name => name,
        name => Environment.GetEnvironmentVariable(name) ?? string.Empty);

    var applied = Migrator.Run(connectionString, variables);
    Console.WriteLine($"Migraciones aplicadas: {applied.Count}");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error en las migraciones: {ex.Message}");
    return 1;
}
