using PathLens.Core;
using Xunit;
using Xunit.Abstractions;

namespace PathLens.Tests;

/// <summary>
/// V2 gate for #15 Command Doctor: 30 seeded resolution cases across cmd and Windows PowerShell 5.1.
/// Pass requires >=95% correct verdict and first match, and zero confident wrong answers (a wrong winner with a
/// verdict other than Unknown). The resolution rules themselves are verified against real shells in ShellGroundTruthTests.
/// </summary>
public class CommandSeededBenchmark(ITestOutputHelper output)
{
    private const string Ext = ".COM;.EXE;.BAT;.CMD";
    private const string Sys = @"C:\Windows\system32;C:\Windows;C:\Program Files\Python311\;C:\Program Files\nodejs\";
    private const string Usr = @"%USERPROFILE%\AppData\Local\Programs\Python\Python312\;%USERPROFILE%\AppData\Local\Microsoft\WindowsApps;C:\tools\bin;C:\tools\old";
    private static readonly HashSet<string> Ps = new(StringComparer.OrdinalIgnoreCase) { "where", "sc", "curl", "wget", "sort", "diff", "cat", "ls", "echo", "mkdir", "Get-Item" };

    public sealed record Case(int Id, string Command, Shell Shell, string[] Files, CommandVerdict Expected, string? Winner,
        string? Cwd = @"C:\work", string System = Sys, string User = Usr, string[]? Aliases = null, string? Paste = null,
        bool NoDefault = false, bool BuiltinsKnown = true);

    private static string Expand(string s) => s.Replace("%USERPROFILE%", @"C:\Users\ana", StringComparison.OrdinalIgnoreCase);
    private const string WA = @"C:\Users\ana\AppData\Local\Microsoft\WindowsApps";
    private const string Py312 = @"C:\Users\ana\AppData\Local\Programs\Python\Python312";

    public static readonly Case[] Cases =
    [
        new(1, "git", Shell.Cmd, [@"C:\tools\bin\git.exe"], CommandVerdict.Resolves, @"C:\tools\bin\git.EXE"),
        new(2, "node", Shell.Cmd, [@"C:\Program Files\nodejs\node.exe", @"C:\tools\bin\node.exe"], CommandVerdict.ShadowedDuplicate, @"C:\Program Files\nodejs\node.EXE"),
        new(3, "build", Shell.Cmd, [@"C:\tools\bin\build.cmd", @"C:\tools\bin\build.bat"], CommandVerdict.ShadowedDuplicate, @"C:\tools\bin\build.BAT"),
        new(4, "build", Shell.Cmd, [@"C:\work\build.cmd", @"C:\tools\bin\build.exe"], CommandVerdict.ShadowedDuplicate, @"C:\work\build.CMD"),
        new(5, "build", Shell.Cmd, [@"C:\work\build.cmd", @"C:\tools\bin\build.exe"], CommandVerdict.Resolves, @"C:\tools\bin\build.EXE", NoDefault: true),
        new(6, "build", Shell.WindowsPowerShell, [@"C:\work\build.cmd", @"C:\tools\bin\build.exe"], CommandVerdict.Resolves, @"C:\tools\bin\build.EXE"),
        new(7, "deploy", Shell.WindowsPowerShell, [@"C:\tools\bin\deploy.ps1", @"C:\tools\bin\deploy.exe"], CommandVerdict.ShadowedDuplicate, @"C:\tools\bin\deploy.ps1"),
        new(8, "deploy", Shell.Cmd, [@"C:\tools\bin\deploy.ps1", @"C:\tools\bin\deploy.exe"], CommandVerdict.Resolves, @"C:\tools\bin\deploy.EXE"),
        new(9, "deploy", Shell.Cmd, [@"C:\tools\bin\deploy.ps1"], CommandVerdict.NotFound, null),
        new(10, "where", Shell.WindowsPowerShell, [@"C:\Windows\system32\where.exe"], CommandVerdict.ShellBuiltinWins, null),
        new(11, "where", Shell.Cmd, [@"C:\Windows\system32\where.exe"], CommandVerdict.Resolves, @"C:\Windows\system32\where.EXE"),
        new(12, "curl", Shell.WindowsPowerShell, [@"C:\Windows\system32\curl.exe"], CommandVerdict.ShellBuiltinWins, null),
        new(13, "python", Shell.Cmd, ["WA:" + WA + @"\python.exe"], CommandVerdict.AppExecutionAliasWins, WA + @"\python.EXE", System: @"C:\Windows\system32"),
        new(14, "python", Shell.Cmd, ["WA:" + WA + @"\python.exe", Py312 + @"\python.exe"], CommandVerdict.ShadowedDuplicate, Py312 + @"\python.EXE", System: @"C:\Windows\system32"),
        new(15, "python", Shell.Cmd, ["WA:" + WA + @"\python.exe", @"C:\tools\bin\python.exe"], CommandVerdict.AppExecutionAliasWins, WA + @"\python.EXE", System: @"C:\Windows\system32"),
        new(16, "python", Shell.Cmd, [@"C:\Program Files\Python311\python.exe", Py312 + @"\python.exe"], CommandVerdict.ShadowedDuplicate, @"C:\Program Files\Python311\python.EXE"),
        new(17, "tool", Shell.Cmd, [@"C:\tools\old\tool.exe", @"C:\tools\bin\tool.exe"], CommandVerdict.ShadowedDuplicate, @"C:\tools\bin\tool.EXE"),
        new(18, "tool", Shell.Cmd, [@"C:\tools\bin\tool.exe"], CommandVerdict.Unknown, null, User: @"%MISSING%\bin;C:\tools\bin"),
        new(19, "tool", Shell.Cmd, [@"C:\tools\bin\tool.exe"], CommandVerdict.Resolves, @"C:\tools\bin\tool.EXE", User: @"C:\tools\bin;%MISSING%\bin"),
        new(20, "tool", Shell.Cmd, [@"C:\work\relbin\tool.exe"], CommandVerdict.Resolves, @"C:\work\relbin\tool.EXE", User: @"relbin", System: @"C:\Windows"),
        new(21, "tool", Shell.Cmd, [@"C:\tools\bin\tool.exe"], CommandVerdict.Unknown, null, Cwd: null, User: @"relbin;C:\tools\bin", NoDefault: true),
        new(22, "tool", Shell.Cmd, [@"C:\tools\bin\tool.exe"], CommandVerdict.Unknown, null, User: @"\\server\share\bin;C:\tools\bin"),
        new(23, "nothing", Shell.Cmd, [], CommandVerdict.NotFound, null),
        new(24, "nothing", Shell.Cmd, [], CommandVerdict.Unknown, null, User: @"%MISSING%\bin"),
        new(25, "node.exe", Shell.Cmd, [@"C:\Program Files\nodejs\node.exe", @"C:\Program Files\nodejs\node.cmd"], CommandVerdict.Resolves, @"C:\Program Files\nodejs\node.exe"),
        new(26, "python3.12", Shell.Cmd, [Py312 + @"\python3.12.exe"], CommandVerdict.Unknown, null),
        new(27, "node", Shell.Cmd, [@"C:\Program Files\nodejs\node.exe"], CommandVerdict.StaleSession, null, Paste: "C:\\nvm\\v16\\node.exe\r\n"),
        new(28, "node", Shell.Cmd, [@"C:\Program Files\nodejs\node.exe"], CommandVerdict.Resolves, @"C:\Program Files\nodejs\node.EXE", Paste: "C:\\Program Files\\nodejs\\node.exe\r\n"),
        new(29, "python", Shell.WindowsPowerShell, [Py312 + @"\python.exe"], CommandVerdict.ShellBuiltinWins, null,
            Paste: "CommandType     Name          Version    Source\n-----------     ----          -------    ------\nAlias           python -> py\nApplication     python.exe    3.12.1150  C:\\Users\\ana\\AppData\\Local\\Programs\\Python\\Python312\\python.exe\n"),
        new(30, "tool", Shell.Cmd, [@"C:\q d\tool.cmd"], CommandVerdict.Resolves, @"C:\q d\tool.CMD", User: "\"C:\\q d\"", Paste: "INFO: Could not find files for the given pattern(s).\n"),
        new(31, "tool", Shell.WindowsPowerShell, [@"C:\q d\tool.cmd"], CommandVerdict.NotFound, null, User: "\"C:\\q d\""),
        new(32, "tool", Shell.WindowsPowerShell, [@"C:\tools\bin\tool.exe"], CommandVerdict.Unknown, null, BuiltinsKnown: false),
    ];

    public static CommandDiagnosis Run(Case c)
    {
        var files = new Dictionary<string, FileKind>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in c.Files) { if (f.StartsWith("WA:")) files[f[3..]] = FileKind.AppExecutionAlias; else files[f] = FileKind.File; }
        return CommandResolution.Diagnose(c.Command, c.Shell, CommandResolution.NewSessionPath(c.System, c.User), Ext, c.Cwd, c.NoDefault,
            c.BuiltinsKnown ? Ps : null, Expand, p => files.TryGetValue(p, out var k) ? k : FileKind.Missing, c.Paste, c.User);
    }

    [Fact]
    public void SeededCasesMeetTheReleaseGate()
    {
        int correct = 0, confidentWrong = 0;
        foreach (var c in Cases)
        {
            var d = Run(c);
            string? winner = d.Verdict is CommandVerdict.Unknown or CommandVerdict.ShellBuiltinWins or CommandVerdict.NotFound or CommandVerdict.StaleSession
                ? null : d.Candidates.FirstOrDefault()?.FilePath;
            bool ok = d.Verdict == c.Expected && string.Equals(winner, c.Winner, StringComparison.OrdinalIgnoreCase);
            if (ok) correct++;
            else if (d.Verdict != CommandVerdict.Unknown) confidentWrong++;
            output.WriteLine($"#{c.Id,2} {c.Shell,-17} {c.Command,-10} expected {c.Expected,-21} got {d.Verdict,-21} {(ok ? "ok" : "WRONG " + winner)}");
        }
        output.WriteLine($"{correct}/{Cases.Length} correct, {confidentWrong} confident wrong");
        Assert.Equal(0, confidentWrong);
        Assert.True(correct >= Math.Ceiling(Cases.Length * 0.95), $"{correct}/{Cases.Length}");
    }

    [Fact]
    public void UserScopeReorderProposalMovesOnlyTheChosenEntryAndKeepsRawText()
    {
        var d = Run(Cases.Single(c => c.Id == 17));
        Assert.Equal(@"%USERPROFILE%\AppData\Local\Programs\Python\Python312\;%USERPROFILE%\AppData\Local\Microsoft\WindowsApps;C:\tools\old;C:\tools\bin", d.ProposedUserPath);
    }

    [Fact]
    public void SystemWinnerIsNotPromisedAUserOnlyFix()
    {
        var d = Run(Cases.Single(c => c.Id == 16));
        Assert.Null(d.ProposedUserPath);
        Assert.Contains(d.Fixes, f => f.Contains("cannot make it win", StringComparison.Ordinal));
    }

    [Fact]
    public void AppExecutionAliasFixPointsToSettingsAndProposesReorder()
    {
        var d = Run(Cases.Single(c => c.Id == 15));
        Assert.StartsWith("Turn off this alias in Settings", d.Fixes[0], StringComparison.Ordinal);
        Assert.Equal(@"%USERPROFILE%\AppData\Local\Programs\Python\Python312\;C:\tools\bin;%USERPROFILE%\AppData\Local\Microsoft\WindowsApps;C:\tools\old", d.ProposedUserPath);
    }

    /// <summary>Found by driving the app on a real PC: real Python 3.12 correctly won, but the report offered a PATH that would make the Store stub win.</summary>
    [Fact]
    public void NeverProposesPromotingAShadowedAppExecutionAlias()
    {
        var d = Run(Cases.Single(c => c.Id == 14));
        Assert.Null(d.ProposedUserPath);
        Assert.DoesNotContain(d.Fixes, f => f.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(d.Notes, n => n.StartsWith("Shadowed app execution alias", StringComparison.Ordinal));
    }

    [Fact]
    public void OnlyOneProposalIsOfferedAndOnlyItsFixPointsToIt()
    {
        var c = Cases.Single(c => c.Id == 17) with { Files = [@"C:\tools\old\tool.exe", @"C:\tools\bin\tool.exe", Py312 + @"\tool.exe"] };
        var d = Run(c);
        Assert.Equal(2, d.Fixes.Count);
        Assert.Single(d.Fixes, f => f.Contains("proposed user Path below", StringComparison.Ordinal));
    }

    [Fact]
    public void StaleSessionNamesTheFileOnlyTheOldWindowSees()
    {
        var d = Run(Cases.Single(c => c.Id == 27));
        Assert.Contains(@"C:\nvm\v16\node.exe", d.Summary, StringComparison.Ordinal);
        Assert.Contains(d.Fixes, f => f.Contains("Close and reopen", StringComparison.Ordinal));
    }

    [Fact]
    public void ParsesGetCommandTableWithSpacesInSourcePath()
    {
        var items = CommandResolution.ParseObserved("CommandType Name Version Source\n----\nApplication     node.exe   18.0.0.0   C:\\Program Files\\nodejs\\node.exe\nAlias  where -> Where-Object\n");
        Assert.Equal(new ObservedItem("Application", @"C:\Program Files\nodejs\node.exe"), items[0]);
        Assert.Equal(new ObservedItem("Alias", "where"), items[1]);
    }

    [Fact]
    public void RejectsPowerShellOutputForCommandPrompt()
        => Assert.Throws<ArgumentException>(() => Run(Cases.Single(c => c.Id == 29) with { Shell = Shell.Cmd }));
}
