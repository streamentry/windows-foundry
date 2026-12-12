using MacroRecorder.Core;
using Xunit;

namespace MacroRecorder.Tests;
public class LogicTests
{
    private static readonly WindowTarget Target=new(100,42,500,"Class","Window");
    [Fact]
    public void FailsClosedOnWrongWindowOrReusedPid()
    {
        var c=new Checklist();c.Add(Target,"Check result");
        Assert.False(c.Verify(Target with{Handle=101}));Assert.False(c.Complete());
        Assert.False(c.Verify(Target with{ProcessStartedUtcTicks=501}));Assert.False(c.Complete());
        Assert.True(c.Verify(Target));Assert.True(c.Complete());Assert.Null(c.Current);
    }
    [Fact]
    public void ResetRequiresNewVerification()
    {
        var c=new Checklist();c.Add(Target,"Step");Assert.True(c.Verify(Target));c.Reset();Assert.False(c.Complete());
        Assert.False(c.Verify(null));Assert.False(c.Complete());
    }
}
