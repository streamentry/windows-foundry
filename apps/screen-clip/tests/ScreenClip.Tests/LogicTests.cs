using ScreenClip.Core;
using Xunit;

namespace ScreenClip.Tests;

public class LogicTests
{
    [Fact]
    public void GeneratesCompleteReportWithoutAutomaticHostDetails()
    {
        string output = BugReport.Markdown(new("Crash", "1. Open app\n2. Click save", "Save", "Crash", ""));
        Assert.Contains("## Reproduction steps", output);
        Assert.Contains("    2. Click save", output);
        Assert.Contains("    Not supplied", output);
    }
    [Fact]
    public void TreatsUserMarkupAsLiteral()
    {
        string output = BugReport.Markdown(new("X", "<script>test</script>", "A", "B", ""));
        Assert.Contains("    <script>test</script>", output);
    }
    [Fact]
    public void RequiresActualAndExpected() => Assert.Throws<ArgumentException>(() => BugReport.Markdown(new("X", "Step", "", "Actual", "")));
}
