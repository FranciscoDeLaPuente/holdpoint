using Dapper;
using Npgsql;

namespace Holdpoint.Gateway.Adapters;

/// <summary>Una herramienta lista para guardar, ya clasificada.</summary>
/// <param name="Name">Nombre exacto de la herramienta.</param>
/// <param name="Description">Descripción que declara el servidor, si la hay.</param>
/// <param name="InputSchemaJson">Esquema de entrada, en JSON.</param>
/// <param name="AnnotationsJson">Anotaciones, en JSON, o <see langword="null"/> si no tiene.</param>
/// <param name="DerivedClassification">Valor numérico de <c>Classification</c>.</param>
public sealed record NewTool(
    string Name, string? Description, string InputSchemaJson, string? AnnotationsJson, short DerivedClassification);

/// <summary>Resultado del alta atómica de un servidor.</summary>
public enum InsertOutcome
{
    /// <summary>Servidor y herramientas guardados.</summary>
    Created,

    /// <summary>Ya hay un servidor con ese nombre (índice <c>servers_name_key</c>).</summary>
    ServerNameTaken,

    /// <summary>Alguna herramienta ya está activa en otro servidor (índice <c>tools_name_active_key</c>).</summary>
    ToolConflict,
}

/// <summary>Repositorio de servidores y herramientas de la gateway (Dapper sobre PostgreSQL).</summary>
/// <param name="dataSource">Origen de conexiones como <c>hp_gateway</c>.</param>
/// <param name="sql">Catálogo de consultas de <c>db/queries/gateway/</c>.</param>
public sealed class ServerRepository(NpgsqlDataSource dataSource, SqlCatalog sql)
{
    private const string UniqueViolation = "23505";
    private const string ServerNameConstraint = "servers_name_key";

    /// <summary>Indica si ya hay un servidor con ese nombre, sin distinguir mayúsculas ni acentos.</summary>
    /// <param name="name">Nombre a comprobar.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns><see langword="true"/> si el nombre ya existe.</returns>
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
    /// <param name="id">Identificador del servidor nuevo.</param>
    /// <param name="name">Nombre del servidor.</param>
    /// <param name="url">URL del servidor MCP.</param>
    /// <param name="credentialEncrypted">Credencial ya cifrada.</param>
    /// <param name="tools">Herramientas que declara el servidor.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns>El resultado del alta; solo <see cref="InsertOutcome.Created"/> deja filas.</returns>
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
        // 23505 (violación de unicidad): también ocurre en carrera, cuando otro alta confirma entre la comprobación
        // previa y el INSERT; el nombre del índice dice cuál de los dos conflictos es.
        catch (PostgresException e) when (e.SqlState == UniqueViolation)
        {
            // La transacción se deshace al salir sin confirmar.
            return e.ConstraintName == ServerNameConstraint ? InsertOutcome.ServerNameTaken : InsertOutcome.ToolConflict;
        }
    }
}
