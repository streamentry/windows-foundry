using LocalAiWorkbench.Core;
using Xunit;

namespace LocalAiWorkbench.Tests;

public class LogicTests
{
    [Fact]
    public void ReportsChangesWithOriginalLineNumbers()
    {
        var r = EvidenceDiff.Compare("A\r\nold\nC", "A\nnew\nC");
        Assert.Equal(1, r.Added);
        Assert.Equal(1, r.Removed);
        Assert.Equal(2, r.Lines.Single(x => x.Kind == "Removed").OldLine);
        Assert.Equal("new", r.Lines.Single(x => x.Kind == "Added").Text);
        Assert.Equal(3, r.Lines.Last().NewLine);
    }
    [Fact]
    public void EmptyAndIdenticalVersions()
    {
        Assert.Empty(EvidenceDiff.Compare("", "").Lines);
        Assert.Equal(0, EvidenceDiff.Compare("a\nb", "a\r\nb").Added);
    }
    [Fact]
    public void RejectsOversizedInput() => Assert.Throws<ArgumentException>(() => EvidenceDiff.Compare(new string('x', 100001), ""));
}
