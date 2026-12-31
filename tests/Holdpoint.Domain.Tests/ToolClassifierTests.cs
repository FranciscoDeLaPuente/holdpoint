using Xunit;

namespace Holdpoint.Domain.Tests;

/// <summary>Historia 1.1, AC-19 a AC-22: clasificación de una herramienta por sus anotaciones.</summary>
public class ToolClassifierTests
{
    [Fact]
    public void AC19_sin_readOnlyHint_ni_destructiveHint_es_Unannotated()
    {
        Assert.Equal(Classification.Unannotated, ToolClassifier.Classify(null, null));
    }

    [Fact]
    public void AC20_con_readOnlyHint_true_es_ReadOnly()
    {
        Assert.Equal(Classification.ReadOnly, ToolClassifier.Classify(true, null));
    }

    [Fact]
    public void AC21_con_readOnlyHint_false_y_destructiveHint_false_explicito_es_Normal()
    {
        Assert.Equal(Classification.Normal, ToolClassifier.Classify(false, false));
    }

    [Fact]
    public void AC22_cualquier_otra_combinacion_es_Destructive()
    {
        Assert.Equal(Classification.Destructive, ToolClassifier.Classify(false, null)); // solo readOnlyHint: false
        Assert.Equal(Classification.Destructive, ToolClassifier.Classify(null, true));  // destructiveHint: true
        Assert.Equal(Classification.Destructive, ToolClassifier.Classify(false, true));
    }
}
