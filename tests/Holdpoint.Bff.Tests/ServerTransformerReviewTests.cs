using Holdpoint.Bff.Data;
using Holdpoint.Bff.Transformers;
using Holdpoint.Domain;
using Xunit;

namespace Holdpoint.Bff.Tests;

/// <summary>Historia 1.2, huecos de la revisión: <see cref="ServerTransformer.ToToolDto"/> sin base de datos.</summary>
public class ServerTransformerReviewTests
{
    [Fact]
    public void Revision_con_clasificacion_y_politica_manuales_mandan_los_dos_valores_con_origen_Manual()
    {
        var row = new ToolRow(Guid.CreateVersion7(), "delete_task", null,
            (short)Classification.Destructive, (short)Classification.Normal, (short)Policy.Block);

        var tool = ServerTransformer.ToToolDto(row);

        Assert.Equal(
            (Classification.Normal, ClassificationSource.Manual, Policy.Block, PolicySource.Manual),
            (tool.Classification, tool.ClassificationSource, tool.Policy, tool.PolicySource));
    }
}
