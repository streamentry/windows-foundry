using FocusBlocker.Core;
using Xunit;

namespace FocusBlocker.Tests;
public class LogicTests
{
    [Fact]
    public void PauseDoesNotConsumeSessionTime()
    {
        var session=new FocusSession();session.Begin("Write a test",2,TimeSpan.Zero);
        session.Pause(TimeSpan.FromSeconds(30));
        Assert.Equal(TimeSpan.FromSeconds(90),session.Left(TimeSpan.FromMinutes(10)));
        session.Resume(TimeSpan.FromMinutes(10));
        Assert.Equal(TimeSpan.FromSeconds(60),session.Left(TimeSpan.FromMinutes(10.5)));
    }
    [Fact]
    public void EndsOnExpiryAndSupportsImmediateOverride()
    {
        var s=new FocusSession();s.Begin("A",1,TimeSpan.Zero);Assert.Equal(TimeSpan.Zero,s.Left(TimeSpan.FromMinutes(1)));Assert.False(s.Active);
        s.Begin("B",5,TimeSpan.Zero);s.End();Assert.False(s.Running);
    }
    [Fact]
    public void RequiresIntention()=>Assert.Throws<ArgumentException>(()=>new FocusSession().Begin(" ",25,TimeSpan.Zero));
}
