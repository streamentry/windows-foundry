using MacroRecorder.Core;
using Xunit;

namespace MacroRecorder.Tests;
public class ReplayTests
{
    private const int Button = 50000, Text = 50020;
    private static readonly UiSelector Step = new("powershell", "Invoice 1001", "ApproveButton", Button, "Approve");

    private static UiWindowInfo Win(string title = "Invoice 1001", string proc = "powershell", params UiElementInfo[] els) =>
        new(1, proc, title, els.Length > 0 ? els : [Approve(), Delete()]);
    private static UiElementInfo Approve(string name = "Approve", bool enabled = true, string id = "ApproveButton") => new(id, Button, name, enabled);
    private static UiElementInfo Delete(string name = "Delete") => new("DeleteButton", Button, name, true);

    [Fact]
    public void ReadyOnlyWhenEverythingStillMatches()
    {
        var plan = ReplayPlanner.Decide(Step, [Win()]);
        Assert.True(plan.Ready); Assert.Equal(0, plan.ElementIndex);
    }

    [Fact]
    public void PicksTheExactWindowAmongOthers()
    {
        var plan = ReplayPlanner.Decide(Step, [Win("Invoice 1002"), Win(), Win(proc: "notepad")]);
        Assert.True(plan.Ready); Assert.Equal("Invoice 1001", plan.Window!.Title);
    }

    [Theory]
    [InlineData("Invoice 1002", "powershell", ReplayVerdict.NoWindow)]
    [InlineData("Invoice 1001 (edited)", "powershell", ReplayVerdict.NoWindow)]
    [InlineData("Invoice 1001", "invoice-impostor", ReplayVerdict.NoWindow)]
    public void StopsWhenTheWindowIsNotTheRecordedOne(string title, string proc, ReplayVerdict expected) =>
        Assert.Equal(expected, ReplayPlanner.Decide(Step, [Win(title, proc)]).Verdict);

    [Fact]
    public void StopsWhenTwoWindowsMatch() =>
        Assert.Equal(ReplayVerdict.AmbiguousWindow, ReplayPlanner.Decide(Step, [Win(), Win()]).Verdict);

    [Fact]
    public void StopsWhenTheControlIsGoneDisabledOrRelabelled()
    {
        Assert.Equal(ReplayVerdict.NoElement, ReplayPlanner.Decide(Step, [Win(els: [Delete()])]).Verdict);
        Assert.Equal(ReplayVerdict.Disabled, ReplayPlanner.Decide(Step, [Win(els: [Approve(enabled: false), Delete()])]).Verdict);
        Assert.Equal(ReplayVerdict.MeaningChanged, ReplayPlanner.Decide(Step, [Win(els: [Approve("Reject"), Delete()])]).Verdict);
        Assert.Equal(ReplayVerdict.MeaningChanged, ReplayPlanner.Decide(Step, [Win(els: [Approve("Delete"), Delete()])]).Verdict);
        Assert.Equal(ReplayVerdict.MeaningChanged, ReplayPlanner.Decide(Step, [Win(els: [Approve("Approve invoice"), Delete()])]).Verdict);
    }

    [Fact]
    public void StopsWhenAnotherControlCarriesTheSameMeaning() =>
        Assert.Equal(ReplayVerdict.DuplicateMeaning, ReplayPlanner.Decide(Step, [Win(els: [Approve(), Delete("Approve")])]).Verdict);

    [Fact]
    public void ToleratesLayoutChangesAndUnrelatedControls()
    {
        var plan = ReplayPlanner.Decide(Step, [Win(els: [new("", Text, "Approve", true), new("HoldButton", Button, "Hold", true), Delete(), Approve()])]);
        Assert.True(plan.Ready); Assert.Equal(3, plan.ElementIndex);
    }

    [Fact]
    public void WithoutAnIdItNeedsExactlyOneTypeAndNameMatch()
    {
        var noId = Step with { AutomationId = "" };
        Assert.True(ReplayPlanner.Decide(noId, [Win(els: [Approve(id: ""), Delete()])]).Ready);
        Assert.Equal(ReplayVerdict.AmbiguousElement, ReplayPlanner.Decide(noId, [Win(els: [Approve(id: ""), Approve(id: "")])]).Verdict);
    }

    [Fact]
    public void IncompleteStepNeverRuns() =>
        Assert.Equal(ReplayVerdict.InvalidStep, ReplayPlanner.Decide(Step with { Name = "" }, [Win()]).Verdict);
}
