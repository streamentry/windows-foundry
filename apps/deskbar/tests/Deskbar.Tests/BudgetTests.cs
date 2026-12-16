using Deskbar.Core;
using Xunit;

namespace Deskbar.Tests;

public class BudgetTests
{
    [Theory]
    [InlineData(10, 15, 15, 45)]
    [InlineData(10, 15, 0, 60)]
    [InlineData(10, 15, 59, 1)]
    [InlineData(23, 59, 30, 30)]
    public void ClockWakesAtTheNextMinute(int h, int m, int s, int expectedSeconds) =>
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), Schedule.UntilNextMinute(new DateTime(2026, 12, 16, h, m, s)));

    [Fact]
    public void SamplingStopsWhenTheBarCannotBeSeenAndSlowsToSavePower()
    {
        Assert.Null(Schedule.SampleInterval(visible: false, minimized: false, energySaver: false, onBattery: false));
        Assert.Null(Schedule.SampleInterval(visible: true, minimized: true, energySaver: false, onBattery: false));
        Assert.Equal(TimeSpan.FromSeconds(3), Schedule.SampleInterval(true, false, false, false));
        Assert.Equal(TimeSpan.FromSeconds(5), Schedule.SampleInterval(true, false, false, true));
        Assert.Equal(TimeSpan.FromSeconds(15), Schedule.SampleInterval(true, false, true, true));
    }

    [Fact]
    public void BudgetDescribesEachWidget()
    {
        var b = new Budget(new DateTime(2026, 12, 16, 9, 0, 0));
        b.Count("clock"); b.Count("clock"); b.Count("battery");
        Assert.Equal("Updates since 09:00: clock 2, battery 1, connection 0 · this bar used 1.5 s of CPU",
            b.Describe(TimeSpan.FromSeconds(1.5), ["clock", "battery", "connection"]));
    }
}
