using Dapper;
using Npgsql;

namespace Holdpoint.Gateway.Adapters;

/// <summary>Una herramienta lista para guardar, ya clasificada.</summary>
public sealed record NewTool(
    string Name, string? Description, string InputSchemaJson, string? AnnotationsJson, short DerivedClassification);

/// <summary>Resultado del alta atómica de un servidor.</summary>
public enum InsertOutcome
{
    Created,
    ServerNameTaken,
    ToolConflict,
}

/// <summary>Repositorio de servidores y herramientas de la gateway (Dapper sobre PostgreSQL).</summary>
public sealed class ServerRepository(NpgsqlDataSource dataSource, SqlCatalog sql)
{
    private const string UniqueViolation = "23505";
    private const string ServerNameConstraint = "servers_name_key";

    /// <summary>Indica si ya hay un servidor con ese nombre, sin distinguir mayúsculas ni acentos.</summary>
    public async Task<bool> ServerNameExistsAsync(string name, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql.Get("servers_name_exists"), new { name }, cancellationToken: cancellationToken));
    }

    /// <summary>
    /// Guarda el servidor y sus herramientas en una transacción: si algo falla, no queda ninguna fila.
    /// Los conflictos de nombre (también en carrera, por los índices únicos) se devuelven como resultado.
    /// </summary>
    public async Task<InsertOutcome> InsertAsync(
        Guid id, string name, string url, byte[] credentialEncrypted, IReadOnlyList<NewTool> tools,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var taken = await connection.QueryAsync<string>(new CommandDefinition(
                sql.Get("tools_active_names"), new { names = tools.Select(t => t.Name).ToArray() },
                transaction, cancellationToken: cancellationToken));
            if (taken.Any())
            {
                return InsertOutcome.ToolConflict;
            }

            await connection.ExecuteAsync(new CommandDefinition(
                sql.Get("servers_insert"), new { id, name, url, credentialEncrypted },
                transaction, cancellationToken: cancellationToken));
            foreach (var tool in tools)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    sql.Get("tools_insert"),
                    new
                    {
                        id = Guid.CreateVersion7(),
                        serversId = id,
                        name = tool.Name,
                        description = tool.Description,
                        inputSchema = tool.InputSchemaJson,
                        annotations = tool.AnnotationsJson,
                        derivedClassification = tool.DerivedClassification,
                    },
                    transaction, cancellationToken: cancellationToken));
            }
            await transaction.CommitAsync(cancellationToken);
            return InsertOutcome.Created;
        }
        catch (PostgresException e) when (e.SqlState == UniqueViolation)
        {
            // La transacción se deshace al salir sin confirmar.
            return e.ConstraintName == ServerNameConstraint ? InsertOutcome.ServerNameTaken : InsertOutcome.ToolConflict;
        }
    }
}
