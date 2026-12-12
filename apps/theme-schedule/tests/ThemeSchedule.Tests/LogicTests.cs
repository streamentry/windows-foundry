using ThemeSchedule.Core;
using Xunit;

namespace ThemeSchedule.Tests;
public class LogicTests
{
    [Fact]
    public void DistinguishesChangedFromUnknown()
    {
        var result=ThemeGuard.Compare(new(true,false,null),new(false,false,true));
        Assert.Equal("Changed",result[0].State);
        Assert.Equal("Unchanged",result[1].State);
        Assert.Equal("Unknown",result[2].State);
    }
    [Fact]
    public void DoesNotInferMissingValues()=>Assert.Equal("Unknown",ThemeGuard.Describe(null,"Light","Dark"));
}
