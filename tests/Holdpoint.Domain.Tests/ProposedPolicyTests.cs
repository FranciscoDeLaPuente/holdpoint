using Xunit;

namespace Holdpoint.Domain.Tests;

/// <summary>Historia 1.1 (spec 1.1.2), AC-1c: política propuesta de cada clasificación.</summary>
public class ProposedPolicyTests
{
    [Fact]
    public void AC1c_ReadOnly_y_Normal_dan_Allow_y_Destructive_y_Unannotated_dan_RequireApproval()
    {
        Assert.Equal(Policy.Allow, ProposedPolicy.For(Classification.ReadOnly));
        Assert.Equal(Policy.Allow, ProposedPolicy.For(Classification.Normal));
        Assert.Equal(Policy.RequireApproval, ProposedPolicy.For(Classification.Destructive));
        Assert.Equal(Policy.RequireApproval, ProposedPolicy.For(Classification.Unannotated));
    }
}
