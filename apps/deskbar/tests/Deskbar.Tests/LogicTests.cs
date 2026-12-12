using Deskbar.Core;
using Xunit;

namespace Deskbar.Tests;
public class LogicTests
{
    [Fact]
    public void CalculatesKernelIncludingIdleCorrectly()
        => Assert.Equal(60d,Metrics.CpuLoad(new(0,0,0),new(40,70,30)));
    [Fact]
    public void RejectsInvalidOrZeroDeltas()
    {Assert.Null(Metrics.CpuLoad(new(10,10,10),new(10,10,10)));Assert.Null(Metrics.CpuLoad(new(10,10,10),new(5,20,20)));Assert.Null(Metrics.CpuLoad(new(0,0,0),new(100,10,10)));}
    [Fact]
    public void UnknownBatteryDoesNotInventCharge()
    {Assert.Contains("unknown",Metrics.Battery(255,255,255),StringComparison.OrdinalIgnoreCase);Assert.Equal("No system battery",Metrics.Battery(255,1,128));}
}
