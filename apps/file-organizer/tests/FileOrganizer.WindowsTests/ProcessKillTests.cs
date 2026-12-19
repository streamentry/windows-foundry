using System.Diagnostics;
using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

/// <summary>
/// Release checklist item 2.2 (docs/releases/file-organizer.md): the move journal survives a real process kill at each
/// journal boundary. A separate child process (FileOrganizer.KillHarness) runs the real journal on a real NTFS folder
/// and pauses at every boundary; this test terminates it from outside (TerminateProcess, no finally blocks, no
/// flushes) at the chosen one. Recovery then runs in this process, a different one, as it would after a restart.
/// Not covered: power loss, disk write caching, or a kill inside File.Move or between the intent's temporary write and
/// its rename (no boundary exists there; the temporary file is ignored by recovery).
/// </summary>
public sealed class ProcessKillTests : IDisposable
{
    private static readonly string[] Names = ["a.txt", "b.txt", "c.txt"];
    private readonly string sandbox = Directory.CreateTempSubdirectory("invoice-kill-").FullName;
    private string Inbox => Path.Combine(sandbox, "inbox");
    private string Store => Path.Combine(sandbox, "journal");
    private string Original(string name) => Path.Combine(Inbox, name);
    private string Filed(string name) => Path.Combine(Inbox, "Documents", name);

    public ProcessKillTests()
    {
        Directory.CreateDirectory(Inbox);
        foreach (string name in Names) File.WriteAllText(Original(name), "content of " + name);
    }

    public void Dispose()
    {
        try { Directory.Delete(sandbox, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Runs the harness. Kills it when the <paramref name="killAt"/>-th boundary named <paramref name="boundary"/>
    /// is reached (null: let it finish). Returns whether it was killed and the boundaries it reported.</summary>
    private static (bool Killed, List<string> Seen) Run(string boundary, int killAt, params string[] args)
    {
        string harness = Path.Combine(AppContext.BaseDirectory, "FileOrganizer.KillHarness.exe");
        Assert.True(File.Exists(harness), "Harness not built next to the tests: " + harness);
        var info = new ProcessStartInfo(harness)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string arg in args) info.ArgumentList.Add(arg);
        using var process = Process.Start(info)!;
        var seen = new List<string>();
        bool killed = false, done = false;
        var deadline = Stopwatch.StartNew();
        while (process.StandardOutput.ReadLine() is { } line)
        {
            Assert.True(deadline.Elapsed < TimeSpan.FromMinutes(1), "Harness did not finish in time.");
            if (line.StartsWith("DONE", StringComparison.Ordinal)) { done = true; continue; }
            Assert.StartsWith("BOUNDARY ", line);
            string name = line["BOUNDARY ".Length..];
            seen.Add(name);
            if (name == boundary && seen.Count(s => s == boundary) == killAt)
            {
                process.Kill(entireProcessTree: true); // TerminateProcess: the child runs no further code
                killed = true;
                break;
            }
            process.StandardInput.WriteLine();
            process.StandardInput.Flush();
        }
        Assert.True(process.WaitForExit(30_000), "Harness did not exit.");
        if (killed) Assert.NotEqual(0, process.ExitCode);
        else Assert.True(done && process.ExitCode == 0, "Harness failed: " + process.StandardError.ReadToEnd());
        return (killed, seen);
    }

    /// <summary>No file lost, duplicated or altered: each one is at exactly one of its two paths, with its content.</summary>
    private void AssertEachFileOnce(out int filed)
    {
        filed = 0;
        foreach (string name in Names)
        {
            bool atOriginal = File.Exists(Original(name)), atFiled = File.Exists(Filed(name));
            Assert.True(atOriginal ^ atFiled, $"{name}: original {atOriginal}, filed {atFiled}");
            Assert.Equal("content of " + name, File.ReadAllText(atOriginal ? Original(name) : Filed(name)));
            if (atFiled) filed++;
        }
    }

    private void AssertAllRestored()
    {
        AssertEachFileOnce(out int filed);
        Assert.Equal(0, filed);
    }

    [Theory]
    [InlineData(nameof(JournalBoundary.IntentPersisted), 1)] // intent written, nothing moved
    [InlineData(nameof(JournalBoundary.FileMoved), 1)]       // first file moved, next intent not yet written
    [InlineData(nameof(JournalBoundary.IntentPersisted), 2)] // one moved, second intent written
    [InlineData(nameof(JournalBoundary.FileMoved), 2)]
    [InlineData(nameof(JournalBoundary.IntentPersisted), 3)]
    [InlineData(nameof(JournalBoundary.FileMoved), 3)]       // every file moved, "finished" marker not written
    public void KilledDuringApplyIsRecoveredByAnotherProcess(string boundary, int occurrence)
    {
        var (killed, seen) = Run(boundary, occurrence, "apply", Store, Inbox);
        Assert.True(killed);
        int intents = seen.Count(s => s == nameof(JournalBoundary.IntentPersisted));
        int moves = seen.Count(s => s == nameof(JournalBoundary.FileMoved));

        AssertEachFileOnce(out int filed);
        Assert.Equal(moves, filed);

        // A fresh journal in this process: the killed process left no lock behind, and the batch reads as interrupted.
        var journal = new MoveJournal(Store);
        var batch = journal.InspectLatest(Inbox)!;
        Assert.False(batch.Finished);
        Assert.Equal(intents, batch.Entries.Count);
        Assert.Equal(moves, batch.CanRestore);
        Assert.Equal(0, batch.NeedsReview);
        Assert.Equal(intents - moves, batch.Entries.Count(e => e.State == RecoveryState.OriginalPresent));

        // No new batch may start until the interrupted one is reviewed.
        Assert.Throws<IOException>(() => journal.Apply(Organizer.Preview(Inbox)));
        AssertEachFileOnce(out _);

        // Recovery restores every moved file, finishes the batch, and is idempotent.
        var after = journal.UndoLatest(Inbox, batch.Id);
        Assert.Equal(0, after.CanRestore);
        Assert.Equal(0, after.NeedsReview);
        Assert.True(after.Finished);
        AssertAllRestored();
        Assert.Equal(0, journal.UndoLatest(Inbox, batch.Id).CanRestore);
        AssertAllRestored();

        // Normal work resumes: a new batch files everything.
        Assert.All(journal.Apply(Organizer.Preview(Inbox)), r => Assert.True(r.Moved, r.Message));
        AssertEachFileOnce(out filed);
        Assert.Equal(Names.Length, filed);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)] // every file restored, recovery report not yet written
    public void KilledDuringUndoIsFinishedByAnotherProcess(int occurrence)
    {
        Assert.False(Run("none", 0, "apply", Store, Inbox).Killed);
        var journal = new MoveJournal(Store);
        var batch = journal.InspectLatest(Inbox)!;
        Assert.True(batch.Finished);
        Assert.Equal(Names.Length, batch.CanRestore);

        var (killed, seen) = Run(nameof(JournalBoundary.FileRestored), occurrence, "undo", Store, Inbox, batch.Id);
        Assert.True(killed);
        Assert.Equal(occurrence, seen.Count);

        AssertEachFileOnce(out int filed);
        Assert.Equal(Names.Length - occurrence, filed);
        var midway = journal.InspectLatest(Inbox)!;
        Assert.Equal(Names.Length - occurrence, midway.CanRestore);
        Assert.Equal(occurrence, midway.Entries.Count(e => e.State == RecoveryState.OriginalPresent));
        Assert.Equal(0, midway.NeedsReview);

        var after = journal.UndoLatest(Inbox, batch.Id);
        Assert.Equal(0, after.CanRestore);
        Assert.Equal(0, after.NeedsReview);
        AssertAllRestored();
    }

    [Fact]
    public void UninterruptedHarnessRunMatchesInProcessJournal()
    {
        // Guards the harness itself: without a kill it reports every boundary and files everything.
        var (killed, seen) = Run("none", 0, "apply", Store, Inbox);
        Assert.False(killed);
        Assert.Equal(Names.Length, seen.Count(s => s == nameof(JournalBoundary.IntentPersisted)));
        Assert.Equal(Names.Length, seen.Count(s => s == nameof(JournalBoundary.FileMoved)));
        AssertEachFileOnce(out int filed);
        Assert.Equal(Names.Length, filed);
        Assert.True(new MoveJournal(Store).InspectLatest(Inbox)!.Finished);
    }
}
