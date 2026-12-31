namespace Holdpoint.Domain;

/// <summary>Clasifica una herramienta MCP a partir de sus anotaciones (AD-9).</summary>
public static class ToolClassifier
{
    /// <summary>Nombre de herramienta reservado por Holdpoint para declarar el objetivo de la sesión.</summary>
    public const string DeclareGoalToolName = "declare_goal";

    /// <summary>Clasifica una herramienta por las anotaciones <c>readOnlyHint</c> y <c>destructiveHint</c> de MCP.</summary>
    /// <param name="readOnlyHint">Anotación <c>readOnlyHint</c>, o <see langword="null"/> si el servidor no la declara.</param>
    /// <param name="destructiveHint">Anotación <c>destructiveHint</c>, o <see langword="null"/> si el servidor no la declara.</param>
    /// <returns>
    /// <see cref="Classification.Unannotated"/> sin ninguna anotación; <see cref="Classification.ReadOnly"/> con
    /// <c>readOnlyHint</c> verdadero; <see cref="Classification.Normal"/> con <c>destructiveHint</c> falso explícito;
    /// y <see cref="Classification.Destructive"/> en el resto de casos.
    /// </returns>
    public static Classification Classify(bool? readOnlyHint, bool? destructiveHint)
    {
        if (readOnlyHint is null && destructiveHint is null)
        {
            return Classification.Unannotated;
        }
        if (readOnlyHint == true)
        {
            return Classification.ReadOnly;
        }
        return destructiveHint == false ? Classification.Normal : Classification.Destructive;
    }
}
