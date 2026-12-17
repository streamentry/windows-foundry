using System.Text.Json;
using PathLens.Core;
using Xunit;
using Xunit.Abstractions;

namespace PathLens.Tests;

/// <summary>
/// Replays Fixtures/resolution-cases.json: 33 seeded cases whose ground truth was taken from the real cmd and Windows
/// PowerShell 5.1 by Fixtures/resolution-cases.ps1. Files are recreated empty in a temp folder, so nothing is run here.
/// Brief gate: at least 95 % correct (or an explicit unknown) and no confidently wrong answer.
/// </summary>
public sealed class ResolutionBenchmarkTests(ITestOutputHelper output) : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "pathlens-bench-" + Guid.NewGuid().ToString("N"));

    private sealed class Probe(string aliasRoot) : IFileProbe
    {
        public string? Find(string path)
        {
            string? dir = Path.GetDirectoryName(path);
            return dir is not null && Directory.Exists(dir) ? Directory.EnumerateFiles(dir, Path.GetFileName(path)).FirstOrDefault() : null;
        }
        public bool IsAppAlias(string path) => path.StartsWith(aliasRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MeetsTheBriefGateOnRealShellGroundTruth()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "resolution-cases.json")));
        string pathExt = doc.RootElement.GetProperty("pathExt").GetString()!;
        string aliasRoot = Path.Combine(root, "wa");
        string Abs(string s) => s.Replace("{R}", root).Replace("{WA}", aliasRoot);
        var probe = new Probe(aliasRoot);
        int total = 0, correct = 0, unknown = 0, wrong = 0, nativeCorrect = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            total++;
            foreach (var f in c.GetProperty("files").EnumerateArray())
            {
                string name = f.GetString()!;
                string file = name.StartsWith("{WA}", StringComparison.Ordinal) ? Abs(name) : Path.Combine(root, name);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllBytes(file, []);
            }
            var shell = c.GetProperty("shell").GetString() == "cmd" ? ShellKind.Cmd : ShellKind.PowerShell;
            string command = c.GetProperty("command").GetString()!;
            var commands = c.GetProperty("shellCommands").EnumerateArray().Select(x => x.GetString()!).ToArray();
            bool isNew = c.GetProperty("question").GetString() == "new";
            var input = isNew
                ? new ResolveInput(command, shell, CommandResolver.NewProcessPath(Abs(c.GetProperty("system").GetString()!), Abs(c.GetProperty("user").GetString()!), x => x),
                    pathExt, Path.Combine(root, "home"), false, shell == ShellKind.PowerShell ? commands : null)
                : new ResolveInput(command, shell, CommandResolver.Split(Abs(c.GetProperty("sessionPath").GetString()!), EntryScope.Session),
                    pathExt, Abs(c.GetProperty("cwd").GetString()!), c.GetProperty("skipCurrentFolder").GetBoolean(), shell == ShellKind.PowerShell ? commands : null);
            var r = CommandResolver.Resolve(input, probe);
            string truth = Abs(c.GetProperty("truth").GetString()!);
            string predicted = r.First is null ? "none" : r.First.Kind == HitKind.ShellCommand ? "shell:" + r.First.Target : r.First.Target;
            bool ok = string.Equals(predicted, truth, StringComparison.OrdinalIgnoreCase);
            bool nativeOk = string.Equals(Abs(c.GetProperty("native").GetString()!), truth, StringComparison.OrdinalIgnoreCase);
            if (!r.Known) unknown++; else if (ok) correct++; else wrong++;
            if (nativeOk) nativeCorrect++;
            output.WriteLine($"{c.GetProperty("id").GetString()} {(r.Known ? ok ? "correct" : "WRONG" : "unknown"),-8} native {(nativeOk ? "correct" : "wrong"),-8} " +
                $"{c.GetProperty("what").GetString()} | {string.Join(", ", r.Findings)}");
        }
        output.WriteLine($"Resolver: {correct}/{total} correct, {unknown} unknown, {wrong} confidently wrong. where/Get-Command in the open terminal: {nativeCorrect}/{total}.");
        Assert.Equal(33, total);
        Assert.Equal(0, wrong);
        Assert.True(correct + unknown >= Math.Ceiling(total * 0.95), $"{correct + unknown}/{total} correct or unknown");
        Assert.True(correct >= Math.Ceiling(total * 0.95), $"{correct}/{total} correct");
    }

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
