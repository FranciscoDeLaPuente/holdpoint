using Holdpoint.Bff.Data;
using Holdpoint.Bff.Presentation;
using Holdpoint.Bff.Transformers;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Services;

/// <summary>Cambios del administrador sobre las herramientas.</summary>
/// <param name="tools">Escrituras de los ajustes de las herramientas.</param>
public sealed class ToolService(ToolRepository tools)
{
    /// <summary>Pone la política manual de una herramienta activa.</summary>
    /// <param name="id">Identificador de la herramienta.</param>
    /// <param name="policy">Política que pone el administrador.</param>
    /// <param name="updatedBy">Nombre para mostrar de quien la pone.</param>
    /// <param name="cancellationToken">Cancela la consulta.</param>
    /// <returns>La herramienta con sus valores efectivos, o <see langword="null"/> si no existe o está retirada.</returns>
    public async Task<ToolDto?> SetPolicyAsync(Guid id, Policy policy, string updatedBy, CancellationToken cancellationToken) =>
        await tools.SetPolicyAsync(id, policy, updatedBy, cancellationToken) is { } row
            ? ServerTransformer.ToToolDto(row)
            : null;

    /// <summary>Pone la clasificación manual de una herramienta activa.</summary>
    /// <param name="id">Identificador de la herramienta.</param>
    /// <param name="classification">Clasificación que pone el administrador.</param>
    /// <param name="updatedBy">Nombre para mostrar de quien la pone.</param>
    /// <param name="cancellationToken">Cancela la consulta.</param>
    /// <returns>La herramienta con sus valores efectivos, o <see langword="null"/> si no existe o está retirada.</returns>
    public async Task<ToolDto?> SetClassificationAsync(
        Guid id, Classification classification, string updatedBy, CancellationToken cancellationToken) =>
        await tools.SetClassificationAsync(id, classification, updatedBy, cancellationToken) is { } row
            ? ServerTransformer.ToToolDto(row)
            : null;
}
