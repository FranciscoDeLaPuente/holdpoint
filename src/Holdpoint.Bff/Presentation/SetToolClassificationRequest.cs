using System.ComponentModel;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Presentation;

/// <summary>Cuerpo de PUT /api/tools/{id}/classification (FR-8).</summary>
[Description("Body of PUT /api/tools/{id}/classification (FR-8).")]
public sealed class SetToolClassificationRequest
{
    /// <summary>Clasificación que pone el administrador. No admite <c>null</c>: no se vuelve a la derivada.</summary>
    [Description("Classification set by the administrator.")]
    public required Classification Classification { get; init; }
}
