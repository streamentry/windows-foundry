using PathLens.Core;
using Xunit;

namespace PathLens.Tests;

/// <summary>
/// Each case is a layout and outcome measured by running marker programs in real cmd.exe and Windows PowerShell 5.1
/// on Windows 11 26200 (Fixtures/measured-*.tsv). The file system here is a stand-in set of paths.
/// </summary>
public class CommandResolverTests
{
    private const string C = @"C:\case";
    private const string PathExt = ".COM;.EXE;.BAT;.CMD;.VBS;.VBE;.JS;.JSE;.WSF;.WSH;.MSC";

    private static ShellResolution Run(ShellKind shell, string command, string path, string[] files, string cwd = C, string pathExt = PathExt)
    {
        var set = new HashSet<string>(files.Select(f => Path.GetFullPath(Path.Combine(C, f))), StringComparer.OrdinalIgnoreCase);
        return CommandResolver.Resolve(shell, command, path, pathExt, cwd, set.Contains);
    }

    // Windows file names are case-insensitive; candidates are spelled with the PATHEXT case (tool.EXE).
    private static void AssertPath(string expected, string? actual) => Assert.Equal(expected, actual, ignoreCase: true);

    private static string? Winner(ShellKind shell, string command, string path, string[] files, string cwd = C) =>
        Run(shell, command, path, files, cwd) is { Kind: WinnerKind.Program } r ? Path.GetRelativePath(C, r.Winner!) : null;

    [Theory]
    // measured: within a folder PATHEXT order decides (.EXE before .CMD) in both shells
    [InlineData(ShellKind.Cmd, @"A\tool.exe")]
    [InlineData(ShellKind.WindowsPowerShell, @"A\tool.exe")]
    public void SameFolderUsesPathextOrder(ShellKind shell, string expected) =>
        AssertPath(expected, Winner(shell, "tool", @"C:\case\A", [@"A\tool.cmd", @"A\tool.exe"]));

    [Theory]
    // measured: cmd runs from the current folder first; PowerShell never does
    [InlineData(ShellKind.Cmd, @"W\tool.exe")]
    [InlineData(ShellKind.WindowsPowerShell, @"A\tool.exe")]
    public void OnlyCmdSearchesTheCurrentFolder(ShellKind shell, string expected) =>
        AssertPath(expected, Winner(shell, "tool", @"C:\case\A", [@"W\tool.exe", @"A\tool.exe"], @"C:\case\W"));

    [Fact]
    public void PowerShellExplainsAProgramOnlyInTheCurrentFolder()
    {
        var r = Run(ShellKind.WindowsPowerShell, "tool", @"C:\case\A", [@"W\tool.exe"], @"C:\case\W");
        Assert.Equal(WinnerKind.NotFound, r.Kind);
        Assert.Contains(r.Reasons, x => x.Contains(@".\tool.exe", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    // measured: PowerShell runs a .ps1 before programs, even in the same folder; cmd ignores .ps1
    [InlineData(ShellKind.WindowsPowerShell, @"A\tool.ps1")]
    [InlineData(ShellKind.Cmd, @"A\tool.exe")]
    public void PowerShellPrefersScriptsInTheSameFolder(ShellKind shell, string expected) =>
        AssertPath(expected, Winner(shell, "tool", @"C:\case\A", [@"A\tool.ps1", @"A\tool.exe"]));

    [Theory]
    // measured: cmd unquotes a quoted PATH entry; PowerShell skips it
    [InlineData(ShellKind.Cmd, @"A x\tool.exe")]
    [InlineData(ShellKind.WindowsPowerShell, @"B\tool.exe")]
    public void QuotedEntriesDifferByShell(ShellKind shell, string expected) =>
        AssertPath(expected, Winner(shell, "tool", "\"C:\\case\\A x\";C:\\case\\B", [@"A x\tool.exe", @"B\tool.exe"]));

    [Theory]
    [InlineData(ShellKind.Cmd)]
    [InlineData(ShellKind.WindowsPowerShell)]
    public void RelativeAndUnexpandedEntries(ShellKind shell)
    {
        // measured: relative entries are relative to the current folder; %VAR% entries are skipped
        AssertPath(@"W\rel\tool.exe", Winner(shell, "tool", @"rel;C:\case\B", [@"W\rel\tool.exe", @"B\tool.exe"], @"C:\case\W"));
        AssertPath(@"B\tool.exe", Winner(shell, "tool", @"%FOUNDRY_FIX%;C:\case\B", [@"A\tool.exe", @"B\tool.exe"]));
    }

    [Theory]
    // measured: built-in cmd commands and PowerShell aliases/functions win over a program of the same name
    [InlineData(ShellKind.Cmd, "dir", WinnerKind.CmdBuiltin)]
    [InlineData(ShellKind.Cmd, "mkdir", WinnerKind.CmdBuiltin)]
    [InlineData(ShellKind.Cmd, "sort", WinnerKind.Program)]
    [InlineData(ShellKind.WindowsPowerShell, "sort", WinnerKind.PowerShellAlias)]
    [InlineData(ShellKind.WindowsPowerShell, "where", WinnerKind.PowerShellAlias)]
    [InlineData(ShellKind.WindowsPowerShell, "curl", WinnerKind.PowerShellAlias)]
    [InlineData(ShellKind.WindowsPowerShell, "mkdir", WinnerKind.PowerShellFunction)]
    [InlineData(ShellKind.WindowsPowerShell, "more", WinnerKind.PowerShellFunction)]
    public void BuiltInsWinOverPrograms(ShellKind shell, string command, WinnerKind expected)
    {
        var r = Run(shell, command, @"C:\case\A", [$@"A\{command}.exe"]);
        Assert.Equal(expected, r.Kind);
        if (expected != WinnerKind.Program) Assert.Contains(r.Reasons, x => x.Contains($"{command}.exe", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ExplicitExtensionSkipsPathext() =>
        AssertPath(@"B\tool.cmd", Winner(ShellKind.Cmd, "tool.cmd", @"C:\case\A;C:\case\B", [@"A\tool.exe", @"B\tool.cmd"]));

    [Fact]
    public void PowerShellNamesProfileFunctionsAsALimit() =>
        Assert.Contains(Run(ShellKind.WindowsPowerShell, "tool", @"C:\case\A", [@"A\tool.exe"]).Limits, l => l.Contains("Get-Command"));

    [Theory]
    [InlineData(@"C:\case\tool")]
    [InlineData("tool && calc")]
    [InlineData(@"..\tool")]
    public void RejectsPathsAndCommandLines(string command) =>
        Assert.Throws<ArgumentException>(() => Run(ShellKind.Cmd, command, @"C:\case\A", []));

    [Fact]
    public void StaleShellListsFoldersAddedSinceItStarted()
    {
        // Observed on this PC: Python 3.12 is in the user PATH but not in an older terminal's PATH.
        const string Py = @"C:\Users\u\AppData\Local\Programs\Python\Python312\";
        var (added, removed) = CommandResolver.CompareSessions(@"C:\Windows\system32;C:\Users\u\AppData\Local\Microsoft\WindowsApps", $@"C:\Windows\system32;{Py};C:\Users\u\AppData\Local\Microsoft\WindowsApps");
        Assert.Equal([Py.TrimEnd('\\')], added);
        Assert.Empty(removed);
    }

    [Fact]
    public void StoreAliasAndSystemPathAreExplained()
    {
        string apps = @"C:\Users\u\AppData\Local\Microsoft\WindowsApps", py = @"C:\Users\u\Python312";
        var store = CommandResolver.Resolve(ShellKind.Cmd, "python", $"{apps};{py}", PathExt, @"C:\Users\u", new HashSet<string>([$@"{apps}\python.exe", $@"{py}\python.exe"], StringComparer.OrdinalIgnoreCase).Contains);
        Assert.Contains(CommandResolver.Explain(store, @"C:\Windows", $"{apps};{py}"), n => n.Contains("App Execution Alias"));

        var system = CommandResolver.Resolve(ShellKind.Cmd, "git", $@"C:\Tools;{py}", PathExt, @"C:\Users\u", new HashSet<string>([@"C:\Tools\git.exe", $@"{py}\git.exe"], StringComparer.OrdinalIgnoreCase).Contains);
        Assert.Contains(CommandResolver.Explain(system, @"C:\Tools", py), n => n.Contains("cannot make"));
    }

    [Fact]
    public void ProposalMovesOneEntryAndKeepsSpellings()
    {
        const string user = @"%USERPROFILE%\AppData\Local\Microsoft\WindowsApps;C:\Users\u\Python312\;C:\Other";
        string expand(string s) => s.Replace("%USERPROFILE%", @"C:\Users\u");
        Assert.Equal(@"C:\Users\u\Python312\;%USERPROFILE%\AppData\Local\Microsoft\WindowsApps;C:\Other",
            CommandResolver.ProposeUserPath(user, @"C:\Users\u\Python312", @"C:\Users\u\AppData\Local\Microsoft\WindowsApps", expand));
        Assert.Null(CommandResolver.ProposeUserPath(user, @"C:\Elsewhere", @"C:\Other", expand));
    }
}
