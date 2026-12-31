using System.Data;
using Dapper;
using Npgsql;

namespace Holdpoint.Bff.Data;

/// <summary>Fila de la lista de servidores.</summary>
/// <param name="Id">Identificador del servidor.</param>
/// <param name="Name">Nombre.</param>
/// <param name="Url">URL del endpoint MCP.</param>
/// <param name="ToolCount">Herramientas activas.</param>
/// <param name="ToolsReadAt">Última lectura de las herramientas (UTC; Npgsql entrega <c>timestamptz</c> como <see cref="DateTime"/>).</param>
public sealed record ServerSummaryRow(Guid Id, string Name, string Url, int ToolCount, DateTime ToolsReadAt);

/// <summary>Fila de un servidor.</summary>
/// <param name="Id">Identificador del servidor.</param>
/// <param name="Name">Nombre.</param>
/// <param name="Url">URL del endpoint MCP.</param>
/// <param name="ToolsReadAt">Última lectura de las herramientas (UTC; Npgsql entrega <c>timestamptz</c> como <see cref="DateTime"/>).</param>
/// <param name="HasCredential">Si tiene credencial; la columna cifrada no la puede leer el bff.</param>
public sealed record ServerRow(Guid Id, string Name, string Url, DateTime ToolsReadAt, bool HasCredential);

/// <summary>Fila de una herramienta activa.</summary>
/// <param name="Id">Identificador de la herramienta.</param>
/// <param name="Name">Nombre exacto.</param>
/// <param name="Description">Descripción, si la hay.</param>
/// <param name="Classification">Clasificación derivada de las anotaciones (número de <c>Classification</c>).</param>
/// <param name="ClassificationOverride">Clasificación que ha puesto el administrador, si la hay (número de <c>Classification</c>).</param>
/// <param name="PolicyOverride">Política que ha puesto el administrador, si la hay (número de <c>Policy</c>).</param>
public sealed record ToolRow(
    Guid Id, string Name, string? Description, short Classification, short? ClassificationOverride, short? PolicyOverride);

/// <summary>Lecturas de servidores y herramientas como <c>hp_bff</c>; las escribe solo la gateway (AD-3).</summary>
/// <param name="dataSource">Origen de datos de PostgreSQL, conectado como <c>hp_bff</c>.</param>
/// <param name="catalog">Catálogo con las consultas SQL.</param>
public sealed class ServerRepository(NpgsqlDataSource dataSource, SqlCatalog catalog)
{
    /// <summary>Lista los servidores por nombre, con su número de herramientas activas.</summary>
    /// <param name="cancellationToken">Cancela la consulta.</param>
    /// <returns>Una fila por servidor.</returns>
    public async Task<IReadOnlyList<ServerSummaryRow>> ListAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ServerSummaryRow>(
            new CommandDefinition(catalog.Get("servers_list"), cancellationToken: cancellationToken));
        return rows.AsList();
    }

    /// <summary>
    /// Lee un servidor y sus herramientas activas, por nombre y con los ajustes manuales del administrador, de una
    /// misma instantánea: una relectura simultánea no deja ver la fecha de antes con las herramientas de después.
    /// </summary>
    /// <param name="id">Identificador del servidor.</param>
    /// <param name="cancellationToken">Cancela las consultas.</param>
    /// <returns>El servidor y sus herramientas, o <see langword="null"/> si no existe.</returns>
    public async Task<(ServerRow Server, IReadOnlyList<ToolRow> Tools)?> ReadAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            catalog.Get("transactions_set_read_only"), transaction: transaction, cancellationToken: cancellationToken));
        var server = await connection.QuerySingleOrDefaultAsync<ServerRow>(new CommandDefinition(
            catalog.Get("servers_read"), new { id }, transaction, cancellationToken: cancellationToken));
        if (server is null)
        {
            return null;
        }
        var tools = await connection.QueryAsync<ToolRow>(new CommandDefinition(
            catalog.Get("tools_list_by_server"), new { serversId = id }, transaction, cancellationToken: cancellationToken));
        return (server, tools.AsList());
    }
}
