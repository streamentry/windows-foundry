using BatchConverter.Core;
using Xunit;

namespace BatchConverter.Tests;

public class LogicTests
{
    [Fact]
    public void FitsWithoutUpscalingOrStretching()
    {
        var c = new DeliveryContract(1200, 1200, 500_000);
        Assert.Equal((1200u, 600u), c.Fit(4000, 2000));
        Assert.Equal((600u, 1200u), c.Fit(2000, 4000));
        Assert.Equal((200u, 300u), c.Fit(200, 300));
    }
    [Fact]
    public void EnforcesAllDeclaredBounds()
    {
        var c = new DeliveryContract(1200, 1200, 500_000);
        Assert.True(c.Pass(1200, 600, 500_000));
        Assert.False(c.Pass(1201, 600, 1));
        Assert.False(c.Pass(1200, 600, 500_001));
        Assert.False(c.Pass(0, 600, 1));
    }
    [Fact]
    public void RejectsInvalidContract() => Assert.Throws<ArgumentException>(() => new DeliveryContract(0, 500, 1000).Validate());
}
