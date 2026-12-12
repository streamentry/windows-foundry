using PathLens.Core;
using Xunit;

namespace PathLens.Tests;

public class CommandCandidatesTests
{
    [Fact]
    public void PreservesDirectoryAndExtensionOrder()
    {
        string one = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "one"));
        string two = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "two"));
        var r = CommandCandidates.Scan("python", one + ";" + two + ";" + one, ".EXE;.CMD", _ => true);
        Assert.Equal(new[] { Path.Combine(one,"python.EXE"), Path.Combine(one,"python.CMD"), Path.Combine(two,"python.EXE"), Path.Combine(two,"python.CMD") }, r.Candidates);
    }
    [Fact]
    public void NeverPassesRelativeOrUnresolvedEntriesToProbe()
    {
        var r = CommandCandidates.Scan("node", "relative;%PATH%;", ".EXE", _ => throw new InvalidOperationException("unexpected probe"));
        Assert.Empty(r.Candidates);
        Assert.Equal(3, r.Skipped.Count);
    }
    [Theory]
    [InlineData("python -V")]
    [InlineData("../python")]
    [InlineData("C:\\python.exe")]
    public void RejectsArbitraryCommandsAndPaths(string command)
        => Assert.Throws<ArgumentException>(() => CommandCandidates.Scan(command, "", ".EXE", _ => false));
}
