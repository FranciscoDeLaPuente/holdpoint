using Dapper;
using Holdpoint.Gateway.Core;
using Microsoft.Extensions.Logging;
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

/// <summary>Resultado de guardar, de forma atómica, un alta o una relectura.</summary>
public enum InsertOutcome
{
    /// <summary>Todo guardado: el alta o la relectura quedan confirmadas.</summary>
    Created,

    /// <summary>Ya hay un servidor con ese nombre (índice <c>servers_name_key</c>).</summary>
    ServerNameTaken,

    /// <summary>Alguna herramienta ya está activa en otro servidor (índice <c>tools_name_active_key</c>).</summary>
    ToolConflict,

    /// <summary>Alguna herramienta trae datos que PostgreSQL no puede guardar (SQLSTATE de las clases 22 y 54).</summary>
    InvalidTools,
}

/// <summary>Repositorio de servidores y herramientas de la gateway (Dapper sobre PostgreSQL).</summary>
/// <param name="dataSource">Origen de conexiones como <c>hp_gateway</c>.</param>
/// <param name="sql">Catálogo de consultas de <c>db/queries/gateway/</c>.</param>
/// <param name="logger">Registro de los rechazos de datos de herramientas; sin él no se registran.</param>
public sealed class ServerRepository(
    NpgsqlDataSource dataSource, SqlCatalog sql, ILogger<ServerRepository>? logger = null)
{
    private const string UniqueViolation = "23505";
    private const string DeadlockDetected = "40P01";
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
    /// Los conflictos de nombre (también en carrera, por los índices únicos) y los datos de herramientas que
    /// PostgreSQL no admite se devuelven como resultado.
    /// </summary>
    /// <param name="id">Identificador del servidor nuevo.</param>
    /// <param name="name">Nombre del servidor.</param>
    /// <param name="url">URL del servidor MCP.</param>
    /// <param name="credentialEncrypted">Credencial ya cifrada, o <see langword="null"/> si el servidor no tiene.</param>
    /// <param name="tools">Herramientas que declara el servidor.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns>El resultado del alta; solo <see cref="InsertOutcome.Created"/> deja filas.</returns>
    public async Task<InsertOutcome> InsertAsync(
        Guid id, string name, string url, byte[]? credentialEncrypted, IReadOnlyList<NewTool> tools,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        // Solo en las sentencias que llevan datos de las herramientas un rechazo de los datos es culpa del servidor MCP.
        var sendingToolData = true;
        try
        {
            var taken = await connection.QueryAsync<string>(new CommandDefinition(
                sql.Get("tools_active_names"), new { names = tools.Select(t => t.Name).ToArray() },
                transaction, cancellationToken: cancellationToken));
            if (taken.Any())
            {
                return InsertOutcome.ToolConflict;
            }

            sendingToolData = false;
            await connection.ExecuteAsync(new CommandDefinition(
                sql.Get("servers_insert"), new { id, name, url, credentialEncrypted },
                transaction, cancellationToken: cancellationToken));
            sendingToolData = true;
            // Por nombre, como la relectura, para no cruzar bloqueos con ella.
            foreach (var tool in tools.OrderBy(t => t.Name, StringComparer.Ordinal))
            {
                await InsertToolAsync(connection, transaction, id, tool, cancellationToken);
            }
            sendingToolData = false;
            await transaction.CommitAsync(cancellationToken);
            return InsertOutcome.Created;
        }
        // La transacción se deshace al salir sin confirmar.
        catch (PostgresException e) when (Rejection(e, sendingToolData) is { } outcome)
        {
            return outcome;
        }
    }

    /// <summary>
    /// Empieza una relectura: abre una transacción y bloquea el servidor hasta que se guarde o se descarte.
    /// Otra relectura del mismo servidor espera aquí.
    /// </summary>
    /// <param name="id">Identificador del servidor.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns>La relectura en curso, o <see langword="null"/> si el servidor no existe.</returns>
    public async Task<PendingRefresh?> LockForRefreshAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        PendingRefresh? refresh = null;
        try
        {
            var transaction = await connection.BeginTransactionAsync(cancellationToken);
            var server = await connection.QuerySingleOrDefaultAsync<LockedServer>(new CommandDefinition(
                sql.Get("servers_lock"), new { id }, transaction, cancellationToken: cancellationToken));
            if (server is not null)
            {
                refresh = new PendingRefresh(this, connection, transaction, id, server.Url, server.CredentialEncrypted);
            }
            return refresh;
        }
        finally
        {
            // Sin relectura que la cierre, la conexión se devuelve aquí y la transacción se deshace.
            if (refresh is null)
            {
                await connection.DisposeAsync();
            }
        }
    }

    /// <summary>Retira, actualiza o reactiva e inserta las herramientas, fija <c>tools_read_at</c> y confirma.</summary>
    private async Task<(InsertOutcome Outcome, ToolComparisonResult? Changes)> SaveRefreshAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid serversId, IReadOnlyList<NewTool> tools,
        CancellationToken cancellationToken)
    {
        var sendingToolData = false;
        try
        {
            var stored = (await connection.QueryAsync<StoredTool>(new CommandDefinition(
                sql.Get("tools_list_stored"), new { serversId }, transaction, cancellationToken: cancellationToken))).AsList();

            sendingToolData = true;
            var taken = await connection.QueryAsync<string>(new CommandDefinition(
                sql.Get("tools_active_names_elsewhere"), new { names = tools.Select(t => t.Name).ToArray(), serversId },
                transaction, cancellationToken: cancellationToken));
            if (taken.Any())
            {
                return (InsertOutcome.ToolConflict, null);
            }

            sendingToolData = false;
            var changes = ToolComparison.Compare(stored, tools);
            var byName = stored.ToDictionary(t => t.Name, StringComparer.Ordinal);
            // Primero se retira y luego se escribe, siempre por nombre, para no cruzar bloqueos.
            foreach (var name in changes.Retired)
            {
                await connection.ExecuteAsync(new CommandDefinition(
                    sql.Get("tools_retire"), new { id = byName[name].Id }, transaction, cancellationToken: cancellationToken));
            }

            sendingToolData = true;
            foreach (var tool in tools.OrderBy(t => t.Name, StringComparer.Ordinal))
            {
                if (byName.TryGetValue(tool.Name, out var known))
                {
                    await connection.ExecuteAsync(new CommandDefinition(
                        sql.Get("tools_update"),
                        new
                        {
                            id = known.Id,
                            description = tool.Description,
                            inputSchema = tool.InputSchemaJson,
                            annotations = tool.AnnotationsJson,
                            derivedClassification = tool.DerivedClassification,
                        },
                        transaction, cancellationToken: cancellationToken));
                }
                else
                {
                    await InsertToolAsync(connection, transaction, serversId, tool, cancellationToken);
                }
            }

            sendingToolData = false;
            await connection.ExecuteAsync(new CommandDefinition(
                sql.Get("servers_set_tools_read_at"), new { id = serversId }, transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return (InsertOutcome.Created, changes);
        }
        catch (PostgresException e) when (Rejection(e, sendingToolData) is { } outcome)
        {
            return (outcome, null);
        }
    }

    private Task<int> InsertToolAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid serversId, NewTool tool,
        CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(
            sql.Get("tools_insert"),
            new
            {
                id = Guid.CreateVersion7(),
                serversId,
                name = tool.Name,
                description = tool.Description,
                inputSchema = tool.InputSchemaJson,
                annotations = tool.AnnotationsJson,
                derivedClassification = tool.DerivedClassification,
            },
            transaction, cancellationToken: cancellationToken));

    /// <summary>Traduce el rechazo de PostgreSQL a resultado; <see langword="null"/> si es un fallo inesperado.</summary>
    private InsertOutcome? Rejection(PostgresException e, bool sendingToolData)
    {
        // 23505 (violación de unicidad): también ocurre en carrera, cuando otra transacción confirma entre la
        // comprobación previa y la escritura; el nombre del índice dice cuál de los dos conflictos es.
        if (e.SqlState == UniqueViolation)
        {
            return e.ConstraintName == ServerNameConstraint ? InsertOutcome.ServerNameTaken : InsertOutcome.ToolConflict;
        }
        // Dos transacciones que se cruzan los mismos nombres de herramienta.
        if (e.SqlState == DeadlockDetected)
        {
            logger?.LogWarning("PostgreSQL detected a deadlock while saving tools (SQLSTATE {SqlState})", e.SqlState);
            return InsertOutcome.ToolConflict;
        }
        // Clases 22 (datos no válidos) y 54 (límite superado).
        if (sendingToolData
            && (e.SqlState.StartsWith("22", StringComparison.Ordinal) || e.SqlState.StartsWith("54", StringComparison.Ordinal)))
        {
            // Solo el SQLSTATE: el mensaje de la excepción puede citar datos que declara el servidor.
            logger?.LogWarning("PostgreSQL rejected the tool data (SQLSTATE {SqlState})", e.SqlState);
            return InsertOutcome.InvalidTools;
        }
        return null;
    }

    /// <summary>Fila del servidor bloqueado.</summary>
    private sealed record LockedServer(string Url, byte[]? CredentialEncrypted);

    /// <summary>Relectura en curso, con el servidor bloqueado. Al descartarla sin guardar no cambia nada.</summary>
    public sealed class PendingRefresh : IAsyncDisposable
    {
        private readonly ServerRepository _repository;
        private readonly NpgsqlConnection _connection;
        private readonly NpgsqlTransaction _transaction;
        private readonly Guid _id;

        internal PendingRefresh(
            ServerRepository repository, NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id,
            string url, byte[]? credentialEncrypted)
        {
            (_repository, _connection, _transaction, _id) = (repository, connection, transaction, id);
            Url = url;
            CredentialEncrypted = credentialEncrypted;
        }

        /// <summary>URL del endpoint MCP.</summary>
        public string Url { get; }

        /// <summary>Credencial cifrada, o <see langword="null"/> si el servidor no tiene.</summary>
        public byte[]? CredentialEncrypted { get; }

        /// <summary>Guarda lo que declara ahora el servidor y confirma. Solo se llama una vez.</summary>
        /// <param name="tools">Herramientas declaradas, ya clasificadas y sin nombres repetidos.</param>
        /// <param name="cancellationToken">Token de cancelación.</param>
        /// <returns>
        /// <see cref="InsertOutcome.Created"/> y lo que cambió, o el rechazo, que no deja ningún cambio.
        /// </returns>
        public Task<(InsertOutcome Outcome, ToolComparisonResult? Changes)> SaveAsync(
            IReadOnlyList<NewTool> tools, CancellationToken cancellationToken = default) =>
            _repository.SaveRefreshAsync(_connection, _transaction, _id, tools, cancellationToken);

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            await _transaction.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
