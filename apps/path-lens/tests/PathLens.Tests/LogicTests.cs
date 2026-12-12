using PathLens.Core;
using Xunit;

namespace PathLens.Tests;

public class LogicTests
{
    [Fact]
    public void PreservesFirstSpellingAndOrder()
    {
        var review = PathAnalyzer.Analyze(@"C:\Tools;c:/tools\;D:\bin");
        Assert.Equal(1, review.DuplicateEntries);
        Assert.Equal(@"C:\Tools;D:\bin", review.Proposed);
    }
    [Fact]
    public void ReportsEmptyEntries()
    {
        var review = PathAnalyzer.Analyze("A;;B;");
        Assert.Equal(2, review.EmptyEntries);
        Assert.Equal("A;B", review.Proposed);
    }
    [Fact]
    public void DoesNotExpandOrNormalizeAmbiguousEntries()
    {
        string raw = "%SystemRoot%\\bin;%systemroot%\\bin;\"C:\\My Tools\"; C:\\bin";
        Assert.Equal(raw, PathAnalyzer.Analyze(raw).Proposed);
    }
    [Fact]
    public void EmptyInputDoesNotInventPath() => Assert.Equal("", PathAnalyzer.Analyze("").Proposed);
    [Fact]
    public void DriveRootAndDriveRelativeAreDistinct()
    {
        Assert.Equal(@"C:\;C:", PathAnalyzer.Analyze(@"C:\;C:").Proposed);
    }
}
