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
    [Fact]
    public void FindsCopiesInArchiveSubfoldersAndReportsTheirPath()
    {
        // Family archives are usually sorted by year/month; a top-level-only scan called every photo missing.
        Directory.CreateDirectory(Path.Combine(archive, "2023", "2023-07"));
        File.WriteAllText(Path.Combine(archive, "2023", "2023-07", "Beach 1.jpg"), "beach");
        File.WriteAllText(Path.Combine(incoming, "IMG_0001.jpg"), "beach");
        File.WriteAllText(Path.Combine(incoming, "IMG_0002.jpg"), "new photo");
        var report = ImportAudit.Compare(incoming, archive);
        var copy = report.Rows.Single(x => x.Incoming == "IMG_0001.jpg");
        Assert.Equal(ImportAudit.Matched, copy.State);
        Assert.Equal(Path.Combine("2023", "2023-07", "Beach 1.jpg"), copy.Match);
        Assert.Equal(ImportAudit.Missing, report.Rows.Single(x => x.Incoming == "IMG_0002.jpg").State);
        Assert.Equal(1, report.ArchiveScanned);
        Assert.Equal(3, report.ArchiveFolders);
    }
    [Fact]
    public void HashesOnlyArchiveFilesWithAnIncomingSize()
    {
        File.WriteAllText(Path.Combine(incoming, "a.jpg"), "1234");
        File.WriteAllText(Path.Combine(archive, "same-size.jpg"), "abcd");
        File.WriteAllText(Path.Combine(archive, "longer.jpg"), "abcdefgh");
        var report = ImportAudit.Compare(incoming, archive);
        Assert.Equal(2, report.ArchiveScanned);
        Assert.Equal(1, report.ArchiveHashed);
        Assert.Equal(ImportAudit.Missing, report.Rows.Single().State);
    }
    [Fact]
    public void ReportsHiddenArchiveFolderInsteadOfSilentlySkippingIt()
    {
        var hidden = Directory.CreateDirectory(Path.Combine(archive, "Private"));
        File.WriteAllText(Path.Combine(hidden.FullName, "kept.jpg"), "kept");
        hidden.Attributes |= FileAttributes.Hidden;
        File.WriteAllText(Path.Combine(incoming, "kept.jpg"), "kept");
        var report = ImportAudit.Compare(incoming, archive);
        Assert.Equal(ImportAudit.Missing, report.Rows.Single().State);
        Assert.Contains(report.Errors, e => e.Contains("Archive folder skipped", StringComparison.Ordinal) && e.Contains("Private", StringComparison.Ordinal));
    }
    [Fact]
    public void ReadsPhoneImportSubfoldersAndNamesThemRelatively()
    {
        Directory.CreateDirectory(Path.Combine(incoming, "DCIM", "100APPLE"));
        File.WriteAllText(Path.Combine(incoming, "DCIM", "100APPLE", "IMG_0005.HEIC"), "x");
        File.WriteAllText(Path.Combine(archive, "old.heic"), "x");
        var row = ImportAudit.Compare(incoming, archive).Rows.Single();
        Assert.Equal(Path.Combine("DCIM", "100APPLE", "IMG_0005.HEIC"), row.Incoming);
        Assert.Equal(ImportAudit.Matched, row.State);
    }
    public void Dispose()
    {
        foreach (var dir in new DirectoryInfo(root).EnumerateDirectories("*", SearchOption.AllDirectories)) dir.Attributes = FileAttributes.Directory;
        Directory.Delete(root, true);
    }
}
