namespace Holdpoint.Domain;

/// <summary>Política propuesta para cada clasificación de herramienta (AD-9). Se calcula, no se guarda.</summary>
public static class ProposedPolicy
{
    /// <summary>Devuelve la política que Holdpoint propone para una clasificación.</summary>
    /// <param name="classification">Clasificación de la herramienta.</param>
    /// <returns>
    /// <see cref="Policy.Allow"/> para <see cref="Classification.ReadOnly"/> y <see cref="Classification.Normal"/>;
    /// <see cref="Policy.RequireApproval"/> para <see cref="Classification.Destructive"/> y <see cref="Classification.Unannotated"/>.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">La clasificación no es un miembro declarado.</exception>
    public static Policy For(Classification classification) => classification switch
    {
        Classification.ReadOnly or Classification.Normal => Policy.Allow,
        Classification.Destructive or Classification.Unannotated => Policy.RequireApproval,
        _ => throw new ArgumentOutOfRangeException(nameof(classification), classification, "Unknown classification."),
    };
}
