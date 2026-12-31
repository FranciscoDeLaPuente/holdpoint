using Holdpoint.Gateway.Adapters;
using Holdpoint.Gateway.Core;
using Xunit;

namespace Holdpoint.Gateway.Tests;

/// <summary>Historia 1.3: la comparación pura de la relectura, sin E/S.</summary>
public sealed class ToolComparisonTests
{
    [Fact]
    public void Matriz_reaparece_con_otras_anotaciones_la_comparacion_la_pone_solo_en_added()
    {
        var result = ToolComparison.Compare(
            [new StoredTool(Guid.CreateVersion7(), "old_task", 1, false)],
            [new NewTool("old_task", null, "{}", null, 3)]);

        Assert.Equal(["old_task"], result.Added);
        Assert.Empty(result.Retired);
        Assert.Empty(result.Changed);
    }
}
