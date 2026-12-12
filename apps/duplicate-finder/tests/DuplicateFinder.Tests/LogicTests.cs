using DuplicateFinder.Core;
using Xunit;

namespace DuplicateFinder.Tests;

public sealed class LogicTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "foundry-photos-" + Guid.NewGuid().ToString("N"));
    private readonly string incoming;
    private readonly string archive;
    public LogicTests()
    {
        incoming = Directory.CreateDirectory(Path.Combine(root, "in")).FullName;
        archive = Directory.CreateDirectory(Path.Combine(root, "archive")).FullName;
    }
    [Fact]
    public void IdentifiesIdenticalContentNotNamesAndNeverChangesFiles()
    {
        File.WriteAllText(Path.Combine(incoming, "renamed.jpg"), "same");
        File.WriteAllText(Path.Combine(archive, "old.jpg"), "same");
        File.WriteAllText(Path.Combine(incoming, "unique.jpg"), "new");
        File.WriteAllText(Path.Combine(archive, "unique.jpg"), "old");
        var report = ImportAudit.Compare(incoming, archive);
        Assert.Equal("Exact hash match", report.Rows.Single(x => x.Incoming == "renamed.jpg").State);
        Assert.Equal("old.jpg", report.Rows.Single(x => x.Incoming == "renamed.jpg").Match);
        Assert.Equal("No match in scanned archive", report.Rows.Single(x => x.Incoming == "unique.jpg").State);
        Assert.Equal("new", File.ReadAllText(Path.Combine(incoming, "unique.jpg")));
        Assert.Equal("old", File.ReadAllText(Path.Combine(archive, "unique.jpg")));
    }
    [Fact]
    public void RefusesOverlappingFolders() => Assert.Throws<ArgumentException>(() => ImportAudit.Compare(incoming, incoming));
    [Fact]
    public void CancelledScanDoesNotClaimSuccess()
    {
        File.WriteAllText(Path.Combine(archive, "old.jpg"), "x");
        Assert.Throws<OperationCanceledException>(() => ImportAudit.Compare(incoming, archive, new CancellationToken(true)));
    }
    public void Dispose() => Directory.Delete(root, true);
}
