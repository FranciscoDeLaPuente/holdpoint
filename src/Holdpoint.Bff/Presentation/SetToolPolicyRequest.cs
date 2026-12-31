using System.ComponentModel;
using Holdpoint.Domain;

namespace Holdpoint.Bff.Presentation;

/// <summary>Cuerpo de PUT /api/tools/{id}/policy (FR-6).</summary>
[Description("Body of PUT /api/tools/{id}/policy (FR-6).")]
public sealed class SetToolPolicyRequest
{
    /// <summary>Política que pone el administrador. No admite <c>null</c>: una política manual no vuelve a la propuesta.</summary>
    [Description("Policy set by the administrator.")]
    public required Policy Policy { get; init; }
}
