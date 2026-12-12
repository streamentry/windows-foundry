using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

public sealed class MoveJournalTests : IDisposable
{
    private readonly string sandbox = Path.Combine(Path.GetTempPath(), "foundry-recovery-" + Guid.NewGuid().ToString("N"));
    private string Inbox => Path.Combine(sandbox, "inbox");
    private string Store => Path.Combine(sandbox, "journal");
    private string Source => Path.Combine(Inbox, "note.txt");
    private string Destination => Path.Combine(Inbox, "Documents", "note.txt");
    private sealed class SimulatedStop : Exception { }
    public MoveJournalTests()
    {
        Directory.CreateDirectory(Inbox);
        File.WriteAllText(Source, "original");
    }

    private MoveJournal NewJournal(JournalBoundary stop) => new(Store, point =>
    {
        if (point == stop) throw new SimulatedStop();
    });

    [Fact]
    public void FinishedBatchCanBeUndoneAndRepeated()
    {
        var journal = new MoveJournal(Store);
        Assert.True(Assert.Single(journal.Apply(Organizer.Preview(Inbox))).Moved);
        var batch = Assert.IsType<RecoveryBatch>(new MoveJournal(Store).InspectLatest(Inbox));
        Assert.True(batch.Finished);
        Assert.Equal(1, batch.CanRestore);
        var undone = journal.UndoLatest(Inbox, batch.Id);
        Assert.Equal(0, undone.CanRestore);
        Assert.Equal(0, undone.NeedsReview);
        Assert.Equal("original", File.ReadAllText(Source));
        Assert.False(File.Exists(Destination));
        Assert.Equal(RecoveryState.OriginalPresent, Assert.Single(journal.UndoLatest(Inbox, batch.Id).Entries).State);
    }

    [Theory]
    [InlineData(JournalBoundary.IntentPersisted, RecoveryState.OriginalPresent)]
    [InlineData(JournalBoundary.FileMoved, RecoveryState.Moved)]
    public void InterruptedApplyReopensWithoutGuessing(JournalBoundary stop, RecoveryState expected)
    {
        Assert.Throws<SimulatedStop>(() => NewJournal(stop).Apply(Organizer.Preview(Inbox)));
        var reopened = new MoveJournal(Store);
        var batch = Assert.IsType<RecoveryBatch>(reopened.InspectLatest(Inbox));
        Assert.False(batch.Finished);
        Assert.Equal(expected, Assert.Single(batch.Entries).State);
        Assert.Throws<IOException>(() => reopened.Apply(Organizer.Preview(Inbox)));
        var undone = reopened.UndoLatest(Inbox, batch.Id);
        Assert.True(undone.Finished);
        Assert.Equal(0, undone.NeedsReview);
        Assert.Equal("original", File.ReadAllText(Source));
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public void InterruptedUndoCanBeInspectedAndRepeated()
    {
        var journal = new MoveJournal(Store);
        journal.Apply(Organizer.Preview(Inbox));
        string id = journal.InspectLatest(Inbox)!.Id;
        Assert.Throws<SimulatedStop>(() => NewJournal(JournalBoundary.FileRestored).UndoLatest(Inbox, id));
        var report = new MoveJournal(Store).UndoLatest(Inbox, id);
        Assert.Equal(RecoveryState.OriginalPresent, Assert.Single(report.Entries).State);
        Assert.Equal("original", File.ReadAllText(Source));
    }

    [Fact]
    public void NeverOverwritesAnOccupiedOriginalPath()
    {
        var journal = new MoveJournal(Store);
        journal.Apply(Organizer.Preview(Inbox));
        File.WriteAllText(Source, "new unrelated file");
        var batch = journal.InspectLatest(Inbox)!;
        Assert.Equal(1, batch.NeedsReview);
        Assert.Equal(1, journal.UndoLatest(Inbox, batch.Id).NeedsReview);
        Assert.Equal("new unrelated file", File.ReadAllText(Source));
        Assert.Equal("original", File.ReadAllText(Destination));
    }

    [Fact]
    public void ChangedDestinationWithSameLengthAndTimestampIsNotRestored()
    {
        var journal = new MoveJournal(Store);
        journal.Apply(Organizer.Preview(Inbox));
        DateTime stamp = File.GetLastWriteTimeUtc(Destination);
        File.WriteAllText(Destination, "modified");
        File.SetLastWriteTimeUtc(Destination, stamp);
        var batch = journal.InspectLatest(Inbox)!;
        Assert.Equal(1, batch.NeedsReview);
        Assert.Equal(1, journal.UndoLatest(Inbox, batch.Id).NeedsReview);
        Assert.False(File.Exists(Source));
        Assert.Equal("modified", File.ReadAllText(Destination));
    }

    [Fact]
    public void WrongBatchIdDoesNotMoveAnything()
    {
        var journal = new MoveJournal(Store);
        journal.Apply(Organizer.Preview(Inbox));
        Assert.Throws<IOException>(() => journal.UndoLatest(Inbox, "wrong"));
        Assert.True(File.Exists(Destination));
        Assert.False(File.Exists(Source));
    }

    [Fact]
    public void CorruptIntentBlocksRecoveryWithoutMovingFiles()
    {
        var journal = new MoveJournal(Store);
        journal.Apply(Organizer.Preview(Inbox));
        string id = journal.InspectLatest(Inbox)!.Id;
        string intent = Assert.Single(Directory.EnumerateFiles(Store, "*.json", SearchOption.AllDirectories));
        File.WriteAllText(intent, "{ invalid");
        Assert.Throws<IOException>(() => journal.UndoLatest(Inbox, id));
        Assert.True(File.Exists(Destination));
        Assert.False(File.Exists(Source));
    }

    [Fact]
    public void BatchWithMultipleFilesRestoresAllUnchangedContents()
    {
        for (int i = 0; i < 30; i++) File.WriteAllText(Path.Combine(Inbox, $"item-{i}.pdf"), $"value-{i}");
        var journal = new MoveJournal(Store);
        Assert.Equal(31, journal.Apply(Organizer.Preview(Inbox)).Count(x => x.Moved));
        var batch = journal.InspectLatest(Inbox)!;
        Assert.Equal(31, batch.CanRestore);
        Assert.Equal(0, journal.UndoLatest(Inbox, batch.Id).NeedsReview);
        for (int i = 0; i < 30; i++) Assert.Equal($"value-{i}", File.ReadAllText(Path.Combine(Inbox, $"item-{i}.pdf")));
    }

    public void Dispose() => Directory.Delete(sandbox, recursive: true);
}
