using Xunit;

namespace Holdpoint.Domain.Tests;

/// <summary>Historia 1.1: motivo nuevo de fallo de conexión, sin versión de MCP común.</summary>
public class ConnectionFailureReasonTests
{
    [Fact]
    public void Matriz_UnsupportedVersion_vale_8()
    {
        Assert.Equal(8, (int)ConnectionFailureReason.UnsupportedVersion);
    }
}
