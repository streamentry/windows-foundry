using Clipbox.Core;
using Xunit;

namespace Clipbox.Tests;
public class CaptureTests
{
    private static ClipboardOffer Offer(string? exe, string? text = "SELECT 1", bool optOut = false, params string[] formats) =>
        new(exe, formats, optOut, text);

    private static CapturePolicy Policy(string list = "code.exe, notepad")
    {
        var p = new CapturePolicy { Enabled = true }; p.SetAllowed(list); return p;
    }

    [Fact]
    public void CapturesOnlyFromNamedApps()
    {
        var p = Policy();
        Assert.Equal(CaptureDecision.Capture, p.Decide(Offer("Code.EXE")));
        Assert.Equal(CaptureDecision.Capture, p.Decide(Offer("notepad.exe")));
        Assert.Equal(CaptureDecision.NotAllowed, p.Decide(Offer("WindowsTerminal.exe")));
    }

    [Fact]
    public void UnknownSourceFailsClosed()
    {
        Assert.Equal(CaptureDecision.UnknownSource, Policy().Decide(Offer(null)));
        Assert.Equal(CaptureDecision.UnknownSource, Policy().Decide(Offer("  ")));
    }

    [Theory]
    [InlineData("ExcludeClipboardContentFromMonitorProcessing")]
    [InlineData("Clipboard Viewer Ignore")]
    public void ExclusionSignalsWinEvenForAllowedApps(string format) =>
        Assert.Equal(CaptureDecision.ExcludedBySource, Policy().Decide(Offer("code.exe", "secret", false, format)));

    [Fact]
    public void HistoryOptOutIsAnExclusion() =>
        Assert.Equal(CaptureDecision.ExcludedBySource, Policy().Decide(Offer("code.exe", "secret", optOut: true)));

    [Fact]
    public void OffByDefaultAndPausedWhenDisabled()
    {
        Assert.Equal(CaptureDecision.Paused, new CapturePolicy().Decide(Offer("code.exe")));
        var p = Policy(); p.Enabled = false;
        Assert.Equal(CaptureDecision.Paused, p.Decide(Offer("code.exe")));
    }

    [Fact]
    public void RejectsEmptyAndOverlongText()
    {
        Assert.Equal(CaptureDecision.NoText, Policy().Decide(Offer("code.exe", null)));
        Assert.Equal(CaptureDecision.TooLong, Policy().Decide(Offer("code.exe", new string('x', CapturePolicy.MaxLength + 1))));
    }

    [Fact]
    public void AllowlistParsingAddsExeAndIgnoresPaths()
    {
        var p = Policy(@"C:\Tools\editor.exe; notepad ,, ");
        Assert.Equal(["editor.exe", "notepad.exe"], p.Allowed.Order());
    }

    [Fact]
    public void CapturedRepeatsReplaceOlderCopyAndLimitDropsOldest()
    {
        var shelf = new SnippetShelf(); var now = DateTimeOffset.UnixEpoch;
        shelf.AddCaptured("same", "code.exe", 30, now); shelf.AddCaptured("same", "code.exe", 30, now);
        Assert.Equal(1, shelf.Count(now));
        for (var i = 0; i < 120; i++) shelf.AddCaptured($"item {i}", "code.exe", 30, now);
        Assert.Equal(100, shelf.Count(now));
        Assert.DoesNotContain(shelf.Find("item 19", now), s => s.Body == "item 19");
        Assert.Single(shelf.Find("item 119", now));
        Assert.StartsWith("code: item 119", shelf.Find("item 119", now)[0].Title);
    }
}
