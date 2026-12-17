using FocusBlocker.Core;
using Xunit;

namespace FocusBlocker.Tests;

public class CheckpointTests
{
    private static readonly TimeSpan T0 = TimeSpan.FromMinutes(1);

    private static CheckpointPolicy Policy(params string[] apps) { var p = new CheckpointPolicy(); p.Start(apps); return p; }

    [Fact]
    public void ParsesNamesWithOrWithoutExeAndDropsDuplicates() =>
        Assert.Equal(["msedge", "Discord"], CheckpointPolicy.ParseApps(" msedge.exe, Discord;\rMSEDGE \n"));

    [Theory]
    [InlineData("a/b")]
    [InlineData("x:y")]
    public void RejectsNamesThatCannotBeApps(string text) =>
        Assert.Throws<ArgumentException>(() => CheckpointPolicy.ParseApps(text));

    [Fact]
    public void ShowsOnlyForChosenAppsWhileRunning()
    {
        var p = Policy("msedge");
        Assert.Equal(CheckpointDecision.None, p.OnForeground("code", false, true, T0));
        Assert.Equal(CheckpointDecision.None, p.OnForeground("msedge", false, false, T0));
        Assert.Equal(CheckpointDecision.None, p.OnForeground("code", false, true, T0));
        Assert.Equal(CheckpointDecision.Show, p.OnForeground("MSEdge", false, true, T0));
        Assert.Equal(1, p.Shown);
    }

    [Fact]
    public void OncePerEntryAndOwnWindowDoesNotCountAsLeaving()
    {
        var p = Policy("msedge");
        Assert.Equal(CheckpointDecision.Show, p.OnForeground("msedge", false, true, T0));
        // The checkpoint brings this app forward; ignoring the checkpoint and going back to the browser asks nothing new.
        Assert.Equal(CheckpointDecision.None, p.OnForeground("FocusBlocker.App", true, true, T0));
        Assert.Equal(CheckpointDecision.None, p.OnForeground("msedge", false, true, T0));
        // Leaving for the task and coming back is a new entry.
        Assert.Equal(CheckpointDecision.None, p.OnForeground("code", false, true, T0));
        Assert.Equal(CheckpointDecision.Show, p.OnForeground("msedge", false, true, T0));
    }

    [Fact]
    public void StayingSilencesCheckpointsForFiveMinutes()
    {
        var p = Policy("msedge");
        p.OnForeground("msedge", false, true, T0); p.Stay(T0);
        p.OnForeground("code", false, true, T0);
        Assert.Equal(CheckpointDecision.None, p.OnForeground("msedge", false, true, T0 + TimeSpan.FromMinutes(4.9)));
        p.OnForeground("code", false, true, T0);
        Assert.Equal(CheckpointDecision.Show, p.OnForeground("msedge", false, true, T0 + TimeSpan.FromMinutes(5)));
        Assert.Equal("Checkpoints this session: 2. Went back: 0. Stayed: 1.", p.Summary());
    }

    [Fact]
    public void ReturningAndANewSessionCount()
    {
        var p = Policy("msedge");
        p.OnForeground("msedge", false, true, T0); p.Return();
        Assert.Equal(CheckpointDecision.Show, p.OnForeground("msedge", false, true, T0));
        Assert.Equal(1, p.Returned);
        p.Start(["discord"]);
        Assert.Equal("No checkpoints this session.", p.Summary());
        Assert.Equal(CheckpointDecision.None, p.OnForeground("msedge", false, true, T0));
    }
}
