namespace Holdpoint.Domain;

/// <summary>Clasifica una herramienta MCP a partir de sus anotaciones (AD-9).</summary>
public static class ToolClassifier
{
    /// <summary>Nombre de herramienta reservado por Holdpoint para declarar el objetivo de la sesión.</summary>
    public const string DeclareGoalToolName = "declare_goal";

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
