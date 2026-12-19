using System.Text.Json;
using PathLens.Core;
using Xunit;
using Xunit.Abstractions;

namespace PathLens.Tests;

/// <summary>
/// Replays Fixtures/resolution-cases.json against CommandResolution.Diagnose. The file holds 33 synthetic cases whose
/// ground truth was recorded from the real cmd.exe and Windows PowerShell 5.1 (Windows 10.0.26300, PowerShell 5.1.26100,
/// 2026-12-17) by Fixtures/resolution-cases.ps1, together with what where.exe (cmd) or Get-Command (PowerShell) said in
/// the same terminal. Nothing is run and no real file is touched: the recorded files are served by an in-memory probe,
/// so the result does not depend on the machine the tests run on.
/// </summary>
public sealed class RealShellCaseReplayTests(ITestOutputHelper output)
{
    private const string Root = @"C:\cdr";
    private const string WindowsApps = @"C:\Users\user\AppData\Local\Microsoft\WindowsApps";

    private sealed record Case(string Id, string Shell, string Question, string What, string Command, string[] Files, string SessionPath,
        string System, string User, string Cwd, bool SkipCurrentFolder, string[] ShellCommands, string Truth, string Native);

    private static string Abs(string s) => s.Replace("{R}", Root).Replace("{WA}", WindowsApps);

    private static (string PathExt, Case[] Cases) Load()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "resolution-cases.json")));
        string S(JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.String ? e.GetProperty(name).GetString()! : "";
        var cases = doc.RootElement.GetProperty("cases").EnumerateArray().Select(c => new Case(
            S(c, "id"), S(c, "shell"), S(c, "question"), S(c, "what"), S(c, "command"),
            c.GetProperty("files").EnumerateArray().Select(f => f.GetString()!).ToArray(),
            S(c, "sessionPath"), S(c, "system"), S(c, "user"), S(c, "cwd"), c.GetProperty("skipCurrentFolder").GetBoolean(),
            c.GetProperty("shellCommands").EnumerateArray().Select(f => f.GetString()!).ToArray(), S(c, "truth"), S(c, "native"))).ToArray();
        return (doc.RootElement.GetProperty("pathExt").GetString()!, cases);
    }

    private static CommandDiagnosis Diagnose(Case c, string pathExt, string? paste = null)
    {
        var files = new Dictionary<string, FileKind>(StringComparer.OrdinalIgnoreCase);
        foreach (string f in c.Files)
            files[f.StartsWith("{WA}", StringComparison.Ordinal) ? Abs(f) : Path.Combine(Root, f)] =
                f.StartsWith("{WA}", StringComparison.Ordinal) ? FileKind.AppExecutionAlias : FileKind.File;
        var shell = c.Shell == "cmd" ? Shell.Cmd : Shell.WindowsPowerShell;
        bool isNew = c.Question == "new";
        // A "session" case asks about the terminal whose PATH was recorded; the rules are the same as for a new
        // session with that PATH, so it is passed as the user PATH. A "new" case uses the recorded system and user PATH.
        var path = isNew ? CommandResolution.NewSessionPath(Abs(c.System), Abs(c.User)) : CommandResolution.NewSessionPath("", Abs(c.SessionPath));
        string cwd = isNew ? Path.Combine(Root, "home") : Abs(c.Cwd);
        var builtins = c.ShellCommands.Select(x => x.Split(' ', 2)[^1]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return CommandResolution.Diagnose(c.Command, shell, path, pathExt, cwd, !isNew && c.SkipCurrentFolder,
            shell == Shell.WindowsPowerShell ? builtins : null, x => x, p => files.TryGetValue(p, out var k) ? k : FileKind.Missing, paste);
    }

    /// <summary>"shell:..." for a built-in, "none" for not found, the file otherwise; null for Unknown.</summary>
    private static string? Predicted(CommandDiagnosis d) => d.Verdict switch
    {
        CommandVerdict.Unknown => null,
        CommandVerdict.ShellBuiltinWins => "shell:",
        CommandVerdict.NotFound => "none",
        _ => d.Candidates[0].FilePath,
    };

    private static bool Same(string? predicted, string truth) =>
        predicted is not null && (predicted == "shell:" ? truth.StartsWith("shell:", StringComparison.Ordinal) : string.Equals(predicted, truth, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void MainResolverMatchesTheRecordedRealShellsWithNoConfidentWrongAnswer()
    {
        var (pathExt, cases) = Load();
        int correct = 0, unknown = 0, wrong = 0, native = 0;
        var unknownIds = new List<string>();
        foreach (var c in cases)
        {
            var d = Diagnose(c, pathExt);
            string? p = Predicted(d);
            bool ok = Same(p, Abs(c.Truth));
            if (p is null) { unknown++; unknownIds.Add(c.Id); } else if (ok) correct++; else wrong++;
            if (string.Equals(Abs(c.Native), Abs(c.Truth), StringComparison.OrdinalIgnoreCase)) native++;
            output.WriteLine($"{c.Id} {(p is null ? "unknown" : ok ? "correct" : "WRONG"),-8} {d.Verdict,-18} {c.What}");
        }
        output.WriteLine($"Command Doctor: {correct}/{cases.Length} correct, {unknown} unknown, {wrong} confidently wrong. " +
            $"where.exe / Get-Command in the recorded terminal: {native}/{cases.Length}.");
        Assert.Equal(33, cases.Length);
        Assert.Equal(17, cases.Count(c => c.Shell == "cmd"));
        Assert.Equal(0, wrong);
        Assert.True(correct >= Math.Ceiling(cases.Length * 0.95), $"{correct}/{cases.Length}");
        // c09: an unexpanded %VAR% entry before the match. Both shells skip it (recorded), but Command Doctor deliberately
        // answers Unknown for an unresolved variable instead of guessing; this pins that conservative choice.
        Assert.Equal(["c09"], unknownIds);
        // Recorded incumbent baseline, kept as data: where.exe / Get-Command named the file that runs in 26 of 33 cases.
        Assert.Equal(26, native);
    }

    /// <summary>
    /// Pastes the recorded where.exe / Get-Command first line into the comparison. A "session" case pastes from the same
    /// terminal, so a StaleSession verdict would be a false alarm; a "new" case pastes from a terminal opened before the
    /// PATH change, so StaleSession is expected exactly when that terminal and a new one disagree.
    /// </summary>
    [Fact]
    public void PastedNativeOutputRaisesStaleSessionOnlyWhenTheTerminalReallyIsStale()
    {
        var (pathExt, cases) = Load();
        foreach (var c in cases)
        {
            string native = Abs(c.Native);
            string paste = native == "none" ? (c.Shell == "cmd" ? "INFO: Could not find files for the given pattern(s).\r\n" : "")
                : native.StartsWith("shell:", StringComparison.Ordinal) ? native[6..] + "\n"
                : c.Shell == "cmd" ? native + "\r\n"
                : $"{(native.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase) ? "ExternalScript" : "Application")}     {Path.GetFileName(native)}     0.0.0.0    {native}\n";
            var d = Diagnose(c, pathExt, paste);
            bool stale = c.Question == "new" && !string.Equals(native, Abs(c.Truth), StringComparison.OrdinalIgnoreCase);
            output.WriteLine($"{c.Id} expected {(stale ? "stale" : "not stale"),-9} got {d.Verdict}");
            if (stale) Assert.True(d.Verdict == CommandVerdict.StaleSession, $"{c.Id}: {d.Verdict}");
            else Assert.True(d.Verdict != CommandVerdict.StaleSession, $"{c.Id}: false StaleSession: {d.Summary}");
        }
    }

    [Fact]
    public void WhereExeAlphabeticalOrderIsExplainedNotReportedAsStale()
    {
        var (pathExt, cases) = Load();
        var d = Diagnose(cases.Single(c => c.Id == "c02"), pathExt, Path.Combine(Root, @"c02\m\tool.cmd") + "\r\n");
        Assert.Equal(CommandVerdict.ShadowedDuplicate, d.Verdict);
        Assert.Equal(Path.Combine(Root, @"c02\m\tool.exe"), d.Candidates[0].FilePath, StringComparer.OrdinalIgnoreCase);
        Assert.Contains(d.Notes, n => n.Contains("alphabetically", StringComparison.Ordinal));
    }

    [Fact]
    public void CmdInternalCommandBeatsAFileWithTheSameName()
    {
        var (pathExt, cases) = Load();
        var d = Diagnose(cases.Single(c => c.Id == "c12"), pathExt);
        Assert.Equal(CommandVerdict.ShellBuiltinWins, d.Verdict);
        Assert.Contains("internal command of cmd.exe", d.Summary, StringComparison.Ordinal);
        Assert.Contains(d.Candidates, x => x.FilePath.EndsWith(@"ver.exe", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PowerShellOpensAnExtensionlessFileInAnEarlierFolderAndSaysSo()
    {
        var (pathExt, cases) = Load();
        var d = Diagnose(cases.Single(c => c.Id == "p03"), pathExt);
        Assert.Equal(Path.Combine(Root, @"p03\f\tool"), d.Candidates[0].FilePath, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("does not run it", d.Summary, StringComparison.Ordinal);
        // Same folder: .exe comes before the extensionless file (p04), and cmd never considers it.
        Assert.EndsWith("tool.exe", Diagnose(cases.Single(c => c.Id == "p04"), pathExt).Candidates[0].FilePath, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PaddedEntryIsIgnoredWithANote()
    {
        var (pathExt, cases) = Load();
        foreach (var id in new[] { "c08", "p07" })
        {
            var d = Diagnose(cases.Single(c => c.Id == id), pathExt);
            Assert.Equal(Path.Combine(Root, id + @"\p\tool.exe"), d.Candidates.Single().FilePath, StringComparer.OrdinalIgnoreCase);
            Assert.Contains(d.Notes, n => n.Contains("space around the entry", StringComparison.Ordinal));
        }
    }
}
