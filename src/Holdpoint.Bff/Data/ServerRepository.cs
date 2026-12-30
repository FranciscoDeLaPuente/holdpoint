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

    /// <summary>Lee un servidor por su id.</summary>
    /// <param name="id">Identificador del servidor.</param>
    /// <param name="cancellationToken">Cancela la consulta.</param>
    /// <returns>La fila, o <see langword="null"/> si no existe.</returns>
    public async Task<ServerRow?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<ServerRow>(
            new CommandDefinition(catalog.Get("servers_read"), new { id }, cancellationToken: cancellationToken));
    }

    /// <summary>Lista las herramientas activas de un servidor, por nombre, con los ajustes manuales del administrador si los hay.</summary>
    /// <param name="serversId">Identificador del servidor.</param>
    /// <param name="cancellationToken">Cancela la consulta.</param>
    /// <returns>Una fila por herramienta activa.</returns>
    public async Task<IReadOnlyList<ToolRow>> ListToolsAsync(Guid serversId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ToolRow>(
            new CommandDefinition(catalog.Get("tools_list_by_server"), new { serversId }, cancellationToken: cancellationToken));
        return rows.AsList();
    }
}
