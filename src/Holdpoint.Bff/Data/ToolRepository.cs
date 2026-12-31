using Dapper;
using Holdpoint.Domain;
using Npgsql;

namespace Holdpoint.Bff.Data;

/// <summary>Escrituras del bff sobre los ajustes de las herramientas (<c>tool_settings</c>, AD-3).</summary>
/// <param name="dataSource">Origen de datos de PostgreSQL, conectado como <c>hp_bff</c>.</param>
/// <param name="catalog">Catálogo con las consultas SQL.</param>
public sealed class ToolRepository(NpgsqlDataSource dataSource, SqlCatalog catalog)
{
    /// <summary>Guarda la política manual de una herramienta activa, sin tocar su clasificación.</summary>
    /// <param name="id">Identificador de la herramienta.</param>
    /// <param name="policy">Política que pone el administrador.</param>
    /// <param name="updatedBy">Nombre para mostrar de quien la pone.</param>
    /// <param name="cancellationToken">Cancela la consulta.</param>
    /// <returns>La herramienta como queda, o <see langword="null"/> si no existe o está retirada.</returns>
    public Task<ToolRow?> SetPolicyAsync(Guid id, Policy policy, string updatedBy, CancellationToken cancellationToken) =>
        UpsertAsync(catalog.Get("tool_settings_upsert_policy"), new { id, policy = (short)policy, updatedBy }, cancellationToken);

    /// <summary>Guarda la clasificación manual de una herramienta activa, sin tocar su política.</summary>
    /// <param name="id">Identificador de la herramienta.</param>
    /// <param name="classification">Clasificación que pone el administrador.</param>
    /// <param name="updatedBy">Nombre para mostrar de quien la pone.</param>
    /// <param name="cancellationToken">Cancela la consulta.</param>
    /// <returns>La herramienta como queda, o <see langword="null"/> si no existe o está retirada.</returns>
    public Task<ToolRow?> SetClassificationAsync(
        Guid id, Classification classification, string updatedBy, CancellationToken cancellationToken) =>
        UpsertAsync(
            catalog.Get("tool_settings_upsert_classification"),
            new { id, classification = (short)classification, updatedBy }, cancellationToken);

    // Cada consulta escribe solo la columna de su ajuste y devuelve la herramienta, o nada si no está activa.
    private async Task<ToolRow?> UpsertAsync(string sql, object parameters, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<ToolRow>(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
    }
}
