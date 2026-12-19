using System.Diagnostics;
using PathLens.Core;
using Xunit;
using Xunit.Abstractions;

namespace PathLens.Tests;

/// <summary>
/// Ground truth on real Windows: synthetic fixture scripts that print their own path are placed in temporary folders,
/// the real cmd.exe and Windows PowerShell 5.1 run the bare name with a controlled PATH, and the file that actually
/// ran must equal Command Doctor's predicted winner. Only fixtures this test wrote are executed; the product never runs anything.
/// </summary>
public sealed class ShellGroundTruthTests : IDisposable
{
    private readonly ITestOutputHelper output;
    private readonly string root = Path.Combine(Path.GetTempPath(), "cmd-doctor-gt-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string a, b, q, cwd;
    private static readonly string Sys32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
    private static readonly string Ps5 = Path.Combine(Sys32, @"WindowsPowerShell\v1.0\powershell.exe");
    private const string PathExt = ".COM;.EXE;.BAT;.CMD";

    public ShellGroundTruthTests(ITestOutputHelper output)
    {
        this.output = output;
        a = Dir("a"); b = Dir("b"); q = Dir("q d"); cwd = Dir("cwd"); Dir(@"cwd\relbin");
    }

    public void Dispose() { try { Directory.Delete(root, true); } catch (IOException) { } }

    private string Dir(string name) { string d = Path.Combine(root, name); Directory.CreateDirectory(d); return d; }

    private static void Fixture(string path) => File.WriteAllText(path,
        path.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase) ? "Write-Output ('RAN ' + $PSCommandPath)" : "@echo RAN %~f0");

    private string RawPath => $"{a};{b};\"{q}\";relbin";

    private static string? Run(string exe, string args, string path, string workDir, bool noDefault)
    {
        var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = workDir };
        psi.Environment["PATH"] = path + ";" + Sys32 + ";" + Path.GetDirectoryName(Ps5);
        psi.Environment["PATHEXT"] = PathExt;
        psi.Environment.Remove("NoDefaultCurrentDirectoryInExePath");
        if (noDefault) psi.Environment["NoDefaultCurrentDirectoryInExePath"] = "1";
        using var p = Process.Start(psi)!;
        string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit(30_000);
        var line = o.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.StartsWith("RAN ", StringComparison.Ordinal));
        return line is null ? null : Path.GetFullPath(line[4..]);
    }

    private static IReadOnlySet<string> RealBuiltins()
    {
        var psi = new ProcessStartInfo(Ps5, "-NoProfile -NonInteractive -Command \"Get-Alias | ForEach-Object Name; Get-Command -CommandType Function,Cmdlet | ForEach-Object Name\"")
        { UseShellExecute = false, RedirectStandardOutput = true };
        using var p = Process.Start(psi)!;
        string o = p.StandardOutput.ReadToEnd();
        p.WaitForExit(60_000);
        return CommandResolution.ParseBuiltins(o);
    }

    private static readonly Lazy<IReadOnlySet<string>> Builtins = new(RealBuiltins);

    private CommandDiagnosis Predict(string name, Shell shell, bool noDefault = false, string? rawPath = null) =>
        CommandResolution.Diagnose(name, shell, CommandResolution.NewSessionPath("", rawPath ?? RawPath), PathExt, cwd, noDefault,
            Builtins.Value, Environment.ExpandEnvironmentVariables,
            f => File.Exists(f) ? FileKind.File : FileKind.Missing);

    private void Check(string name, Shell shell, bool noDefault = false, string? rawPath = null)
    {
        string? ran = shell == Shell.Cmd
            ? Run(Path.Combine(Sys32, "cmd.exe"), "/d /c " + name, rawPath ?? RawPath, cwd, noDefault)
            : Run(Ps5, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command " + name, rawPath ?? RawPath, cwd, false);
        var d = Predict(name, shell, noDefault, rawPath);
        string? predicted = d.Verdict is CommandVerdict.ShellBuiltinWins or CommandVerdict.Unknown ? null : d.Candidates.FirstOrDefault()?.FilePath;
        output.WriteLine($"{shell} {name}{(noDefault ? " (NoDefaultCurrentDirectoryInExePath)" : "")}: ran={ran ?? "<no fixture>"} predicted={predicted ?? "<none>"} verdict={d.Verdict}");
        Assert.NotEqual(CommandVerdict.Unknown, d.Verdict);
        Assert.Equal(ran, predicted, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void DirectoryOrderBeatsExtensionOrder()
    {
        Fixture(Path.Combine(a, "t1.cmd")); Fixture(Path.Combine(b, "t1.bat"));
        Check("t1", Shell.Cmd); Check("t1", Shell.WindowsPowerShell);
    }

    [Fact]
    public void SameFolderFollowsPathExtOrder()
    {
        Fixture(Path.Combine(a, "t2.cmd")); Fixture(Path.Combine(a, "t2.bat"));
        Check("t2", Shell.Cmd); Check("t2", Shell.WindowsPowerShell);
    }

    [Fact]
    public void PowerShellScriptWinsInPowerShellButIsIgnoredByCmd()
    {
        Fixture(Path.Combine(a, "t3.ps1")); Fixture(Path.Combine(b, "t3.cmd"));
        Fixture(Path.Combine(a, "t4.ps1")); Fixture(Path.Combine(a, "t4.cmd"));
        Fixture(Path.Combine(b, "t5.ps1")); Fixture(Path.Combine(a, "t5.cmd"));
        foreach (var t in new[] { "t3", "t4", "t5" }) { Check(t, Shell.Cmd); Check(t, Shell.WindowsPowerShell); }
    }

    [Fact]
    public void QuotedPathEntryRunsInCmdButNotInPowerShell()
    {
        Fixture(Path.Combine(q, "t6.cmd"));
        Check("t6", Shell.Cmd);
        Check("t6", Shell.WindowsPowerShell); // predicted NotFound, nothing ran
    }

    [Fact]
    public void CurrentDirectoryWinsOnlyInCmdAndOnlyWithoutOptOut()
    {
        Fixture(Path.Combine(cwd, "t7.cmd")); Fixture(Path.Combine(b, "t7.bat"));
        Check("t7", Shell.Cmd);
        Check("t7", Shell.Cmd, noDefault: true);
        Check("t7", Shell.WindowsPowerShell);
    }

    [Fact]
    public void RelativePathEntryResolvesAgainstWorkingFolder()
    {
        Fixture(Path.Combine(cwd, "relbin", "t8.cmd"));
        Check("t8", Shell.Cmd); Check("t8", Shell.WindowsPowerShell);
    }

    [Fact]
    public void PowerShellAliasBeatsFileOnPath()
    {
        Fixture(Path.Combine(a, "where.cmd"));
        Check("where", Shell.Cmd);
        var d = Predict("where", Shell.WindowsPowerShell);
        Assert.Equal(CommandVerdict.ShellBuiltinWins, d.Verdict);
        Assert.Null(Run(Ps5, "-NoProfile -NonInteractive -Command where", RawPath, cwd, false)); // Where-Object ran, not the fixture
    }

    /// <summary>Ported from the resolver branch's real-shell cases and refined here: cmd skips an entry with a space on
    /// either side; PowerShell 5.1 skips a trailing space but tolerates a leading one.</summary>
    [Fact]
    public void PathEntryWithSpacesFollowsEachShellsRule()
    {
        Fixture(Path.Combine(a, "t9.cmd")); Fixture(Path.Combine(b, "t9.cmd"));
        foreach (string padded in new[] { $" {a} ;{b}", $" {a};{b}", $"{a} ;{b}" })
        {
            Check("t9", Shell.Cmd, rawPath: padded);
            Check("t9", Shell.WindowsPowerShell, rawPath: padded);
        }
    }

    /// <summary>cmd.exe runs its internal ver command, not a ver.cmd on PATH (where.exe lists the file).</summary>
    [Fact]
    public void CmdInternalCommandBeatsFileOnPath()
    {
        Fixture(Path.Combine(a, "ver.cmd"));
        Check("ver", Shell.Cmd);
        Assert.Equal(CommandVerdict.ShellBuiltinWins, Predict("ver", Shell.Cmd).Verdict);
    }

    /// <summary>Incumbent baseline: where.exe skips quoted PATH entries, so it reports nothing for a file cmd.exe does run.</summary>
    [Fact]
    public void WhereExeMissesQuotedEntryThatCmdRuns()
    {
        Fixture(Path.Combine(q, "t6.cmd"));
        var psi = new ProcessStartInfo(Path.Combine(Sys32, "where.exe"), "t6") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = cwd };
        psi.Environment["PATH"] = RawPath; psi.Environment["PATHEXT"] = PathExt;
        using var p = Process.Start(psi)!;
        string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(10_000);
        output.WriteLine($"where.exe t6 -> '{o.Trim()}' exit {p.ExitCode}; cmd.exe ran {Run(Path.Combine(Sys32, "cmd.exe"), "/d /c t6", RawPath, cwd, false)}");
        Assert.Equal("", o.Trim());
        Assert.Equal(Path.Combine(q, "t6.cmd"), Predict("t6", Shell.Cmd).Candidates[0].FilePath, StringComparer.OrdinalIgnoreCase);
    }
}
