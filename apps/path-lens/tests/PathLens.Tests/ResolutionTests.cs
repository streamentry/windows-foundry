using PathLens.Core;
using Xunit;

namespace PathLens.Tests;

public class ResolutionTests
{
    private sealed class FakeProbe(params string[] files) : IFileProbe
    {
        public string? Find(string path) => files.FirstOrDefault(f => f.Equals(path, StringComparison.OrdinalIgnoreCase));
        public bool IsAppAlias(string path) => path.Contains(@"\Microsoft\WindowsApps\", StringComparison.OrdinalIgnoreCase);
    }

    private static ResolveInput Cmd(string command, string path, string? cwd = @"C:\home") =>
        new(command, ShellKind.Cmd, CommandResolver.Split(path, EntryScope.Session), ".COM;.EXE;.BAT;.CMD", cwd);

    private static ResolveInput Ps(string command, string path, params string[] shellCommands) =>
        new(command, ShellKind.PowerShell, CommandResolver.Split(path, EntryScope.Session), ".COM;.EXE;.BAT;.CMD", @"C:\home", false, shellCommands);

    [Fact]
    public void CmdUsesPathextOrderInsideAFolderNotAlphabetical()
    {
        var r = CommandResolver.Resolve(Cmd("tool", @"C:\m"), new FakeProbe(@"C:\m\tool.cmd", @"C:\m\tool.exe"));
        Assert.Equal(@"C:\m\tool.exe", r.First!.Target);
        Assert.Contains(Finding.OtherFileSameFolder, r.Findings);
    }

    [Fact]
    public void PowerShellPrefersScriptsThenPathextThenTheBareName()
    {
        var probe = new FakeProbe(@"C:\n\tool", @"C:\n\tool.cmd", @"C:\n\tool.ps1");
        var r = CommandResolver.Resolve(Ps("tool", @"C:\n"), probe);
        Assert.Equal(@"C:\n\tool.ps1", r.First!.Target);
        Assert.Equal(HitKind.Script, r.First.Kind);
        Assert.Equal(new[] { @"C:\n\tool.cmd", @"C:\n\tool" }, r.Later.Select(h => h.Target));
    }

    [Fact]
    public void PowerShellWithoutItsReportIsUnknownNotAGuess()
    {
        var input = Ps("python", @"C:\k") with { ShellCommands = null };
        var r = CommandResolver.Resolve(input, new FakeProbe(@"C:\k\python.exe"));
        Assert.False(r.Known);
        Assert.Contains(UnknownReason.PowerShellCommandsNotReported, r.Unknowns);
    }

    [Fact]
    public void ReportedAliasComesBeforeFiles()
    {
        var r = CommandResolver.Resolve(Ps("where", @"C:\Windows\System32", "Alias where"), new FakeProbe(@"C:\Windows\System32\where.exe"));
        Assert.Equal(HitKind.ShellCommand, r.First!.Kind);
        Assert.Contains(Finding.ShellCommandFirst, r.Findings);
    }

    [Fact]
    public void NetworkFolderBeforeAnyMatchMakesTheResultUnknown()
    {
        var before = CommandResolver.Resolve(Cmd("tool", @"\\server\tools;C:\p"), new FakeProbe(@"C:\p\tool.exe"));
        Assert.False(before.Known);
        var after = CommandResolver.Resolve(Cmd("tool", @"C:\p;\\server\tools"), new FakeProbe(@"C:\p\tool.exe"));
        Assert.True(after.Known);
    }

    [Fact]
    public void CmdBuiltInsWinOverFiles()
    {
        var r = CommandResolver.Resolve(Cmd("ver", @"C:\v"), new FakeProbe(@"C:\v\ver.exe"));
        Assert.Equal(HitKind.ShellCommand, r.First!.Kind);
    }

    [Fact]
    public void CmdStripsQuotesButPowerShellSkipsQuotedEntries()
    {
        var probe = new FakeProbe(@"C:\q q\tool.exe", @"C:\p\tool.exe");
        Assert.Equal(@"C:\q q\tool.exe", CommandResolver.Resolve(Cmd("tool", "\"C:\\q q\";C:\\p"), probe).First!.Target);
        var ps = CommandResolver.Resolve(Ps("tool", "\"C:\\q q\";C:\\p"), probe);
        Assert.Equal(@"C:\p\tool.exe", ps.First!.Target);
        Assert.Contains(Finding.IgnoredQuotedEntry, ps.Findings);
    }

    [Fact]
    public void SystemPathBeatsUserPathAndIsExplained()
    {
        var path = CommandResolver.NewProcessPath(@"C:\old", @"C:\new", x => x);
        var r = CommandResolver.Resolve(Cmd("python", "") with { Path = path }, new FakeProbe(@"C:\old\python.exe", @"C:\new\python.exe"));
        Assert.Equal(@"C:\old\python.exe", r.First!.Target);
        Assert.Contains(Finding.SystemBeforeUser, r.Findings);
    }

    [Fact]
    public void DetectsAStaleSession()
    {
        var probe = new FakeProbe(@"C:\old\tool.exe", @"C:\new\tool.exe");
        var session = CommandResolver.Resolve(Cmd("tool", @"C:\old"), probe);
        var fresh = CommandResolver.Resolve(Cmd("tool", "") with { Path = CommandResolver.NewProcessPath(@"C:\new", "", x => x) }, probe);
        Assert.True(CommandResolver.IsStale(session, fresh));
        Assert.False(CommandResolver.IsStale(session, session));
    }

    [Fact]
    public void StoreAliasIsNamed()
    {
        string alias = @"C:\Users\u\AppData\Local\Microsoft\WindowsApps\python.exe";
        var r = CommandResolver.Resolve(Ps("python", @"C:\Users\u\AppData\Local\Microsoft\WindowsApps;C:\k"), new FakeProbe(alias, @"C:\k\python.exe"));
        Assert.Equal(HitKind.AppAlias, r.First!.Kind);
        Assert.Contains(Finding.AppAliasFirst, r.Findings);
    }

    [Fact]
    public void RouteShowsEveryStopInOrder()
    {
        var r = CommandResolver.Resolve(Cmd("tool", @"C:\a;;%X%;C:\b;C:\a;C:\c", cwd: null) with { SkipCurrentFolder = true },
            new FakeProbe(@"C:\b\tool.exe", @"C:\c\tool.cmd"));
        Assert.Equal(new[] { StopState.NoMatch, StopState.Skipped, StopState.Match, StopState.Duplicate, StopState.Shadowed },
            r.Route.Select(x => x.State));
        Assert.Equal(Finding.IgnoredUnexpandedEntry, r.Route[1].SkipReason);
        Assert.Equal(new[] { @"C:\b\tool.exe" }, r.Route[2].Files);
    }

    [Fact]
    public void FileBehindAnAliasIsShadowed()
    {
        var r = CommandResolver.Resolve(Ps("where", @"C:\s", "Alias where"), new FakeProbe(@"C:\s\where.exe"));
        Assert.Equal(StopState.Shadowed, r.Route.Single().State);
    }

    [Fact]
    public void ParsesACmdReport()
    {
        var r = SessionReport.TryParse("CDR1 cmd\r\nC:\\work\r\nPath=C:\\Program Files (x86)\\x;C:\\p\r\nPATHEXT=.COM;.EXE\r\nNODEFCWD\r\n")!;
        Assert.Equal(ShellKind.Cmd, r.Shell);
        Assert.Equal(@"C:\work", r.CurrentFolder);
        Assert.Equal(@"C:\Program Files (x86)\x;C:\p", r.Path);
        Assert.True(r.SkipCurrentFolder);
    }

    [Fact]
    public void ParsesAPowerShellReport()
    {
        var r = SessionReport.TryParse("CDR1 powershell\nCWD C:\\w\nPATH C:\\a\nPATHEXT .EXE\nHIT Alias where\nHIT Application C:\\Windows\\System32\\where.exe\n")!;
        Assert.Equal(new[] { "Alias where" }, r.ShellCommands);
        Assert.Equal(new[] { @"C:\Windows\System32\where.exe" }, r.ObservedFiles);
        Assert.Equal(new[] { "Alias where" }, r.ToInput("where").ShellCommands);
    }

    [Fact]
    public void ParsesAReportPastedIntoAWinUITextBox()
    {
        // WinUI TextBox stores line breaks as a bare carriage return.
        var r = SessionReport.TryParse("CDR1 cmd\rC:\\work\rPATH=C:\\p\rPATHEXT=.EXE")!;
        Assert.Equal(@"C:\work", r.CurrentFolder);
        Assert.Equal(@"C:\p", r.Path);
    }

    [Theory]
    [InlineData("")]
    [InlineData("PATH C:\\a")]
    [InlineData("CDR1 bash\nPATH x\nPATHEXT .EXE")]
    [InlineData("CDR1 cmd\nC:\\w")]
    public void RejectsTextThatIsNotAReport(string text) => Assert.Null(SessionReport.TryParse(text));

    [Theory]
    [InlineData("python'; Remove-Item x; '")]
    [InlineData("a b")]
    [InlineData("..\\x")]
    public void ReportCommandRefusesNamesThatCouldCarryCode(string name) =>
        Assert.Throws<ArgumentException>(() => SessionReport.PowerShellCommand(name));
}
