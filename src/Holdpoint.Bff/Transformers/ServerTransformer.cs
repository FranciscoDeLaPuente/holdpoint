using Holdpoint.Bff.Data;
using Holdpoint.Bff.Presentation;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Transformers;

/// <summary>Convierte las filas de servidores y herramientas en los DTO de la API. Es puro: no toca la base ni la red.</summary>
public static class ServerTransformer
{
    /// <summary>Convierte una fila de herramienta. Lo que ha puesto el administrador manda sobre lo derivado y lo propuesto.</summary>
    /// <param name="row">Fila leída de la base.</param>
    /// <returns>La herramienta con su clasificación y su política efectivas, y el origen de cada una.</returns>
    public static ToolDto ToToolDto(ToolRow row)
    {
        var classification = (Classification)(row.ClassificationOverride ?? row.Classification);
        var classificationSource = row.ClassificationOverride is null ? ClassificationSource.Derived : ClassificationSource.Manual;
        // La propuesta se calcula sobre la clasificación efectiva y no se guarda (AD-7).
        var policy = (Policy?)row.PolicyOverride ?? ProposedPolicy.For(classification);
        var policySource = row.PolicyOverride is null ? PolicySource.Proposed : PolicySource.Manual;
        return new ToolDto(row.Id, row.Name, row.Description, classification, classificationSource, policy, policySource);
    }

    /// <summary>Convierte un servidor y sus herramientas activas.</summary>
    /// <param name="server">Fila del servidor.</param>
    /// <param name="tools">Filas de sus herramientas activas.</param>
    /// <returns>El servidor, con <c>hasCredential</c> según su fila.</returns>
    public static ServerDto ToServerDto(ServerRow server, IEnumerable<ToolRow> tools) =>
        new(server.Id, server.Name, server.Url, server.HasCredential, ToUtc(server.ToolsReadAt), tools.Select(ToToolDto).ToList());

    /// <summary>Convierte una fila de la lista de servidores.</summary>
    /// <param name="row">Fila leída de la base.</param>
    /// <returns>El elemento de la lista.</returns>
    public static ServerSummaryDto ToSummaryDto(ServerSummaryRow row) =>
        new(row.Id, row.Name, row.Url, row.ToolCount, ToUtc(row.ToolsReadAt));

    private static DateTimeOffset ToUtc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
