using System.Security.Cryptography;
using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

/// <summary>
/// Release checklist item 2.3 (docs/releases/file-organizer.md), cloud placeholders: a file whose content is not on this
/// PC (OneDrive Files On-Demand and other cloud sync providers) must be treated as unavailable, never read, hashed or
/// moved, because reading it downloads it or fails offline. Windows usually hides the placeholder's reparse point from
/// ordinary apps, so these files are recognised by the Offline and recall attributes.
/// The tests set the Offline attribute on real NTFS files; the two recall attributes cannot be set by an app, so they
/// are covered by the attribute check alone. Real Cloud Files placeholders are in CloudFilesPlaceholderTests.
/// </summary>
public sealed class CloudPlaceholderTests : IDisposable
{
    private const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;
    private const FileAttributes Pinned = (FileAttributes)0x00080000;

    private readonly string sandbox = Directory.CreateTempSubdirectory("invoice-cloud-").FullName;
    private string Inbox => Path.Combine(sandbox, "inbox");
    private string Store => Path.Combine(sandbox, "journal");
    private string Source => Path.Combine(Inbox, "note.txt");
    private string Destination => Path.Combine(Inbox, "Documents", "note.txt");

    public CloudPlaceholderTests()
    {
        Directory.CreateDirectory(Inbox);
        File.WriteAllText(Source, "original");
    }

    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(sandbox, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(sandbox, true);
    }

    private static void MarkOnlineOnly(string path)
    {
        File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Offline);
        Assert.True((File.GetAttributes(path) & FileAttributes.Offline) != 0, "NTFS did not keep the Offline attribute.");
    }

    [Theory]
    [InlineData(FileAttributes.Offline, true)]
    [InlineData(RecallOnOpen, true)]
    [InlineData(RecallOnDataAccess, true)]
    [InlineData(FileAttributes.Archive | RecallOnDataAccess, true)]
    [InlineData(FileAttributes.Archive, false)]
    [InlineData(FileAttributes.ReadOnly, false)]
    [InlineData(FileAttributes.Normal, false)]
    [InlineData(FileAttributes.Archive | Pinned, false)] // "Always keep on this device": content is local
    public void RecognisesFilesWhoseContentIsNotOnThisPc(FileAttributes attributes, bool notLocal) =>
        Assert.Equal(notLocal, Organizer.IsNotLocal(attributes));

    [Fact]
    public void HiddenFileInTheFilingPlanIsSkippedNotReportedAsGone()
    {
        // Not a cloud file: the file exists and is hidden, so the plan must say it was skipped, not that it is gone.
        string path = Path.Combine(Inbox, "scan.pdf");
        File.WriteAllText(path, "invoice");
        File.SetAttributes(path, FileAttributes.Hidden);
        var invoice = new ConfirmedInvoice("scan.pdf", new string('0', 64), "Contoso Ltd", "INV-7", "2026-03-04", "EUR", "10.00", false);

        var plan = InvoiceFiling.Plan(Inbox, [invoice]);
        Assert.Equal(ReviewText.Format("DocSkippedSpecial"), plan.Problems["scan.pdf"]);
        Assert.True(Assert.Single(plan.Moves.Items).Conflict);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void OnlineOnlyFileIsLeftOutOfThePreview()
    {
        File.WriteAllText(Path.Combine(Inbox, "local.pdf"), "local");
        MarkOnlineOnly(Source);

        var item = Assert.Single(Organizer.Preview(Inbox).Items);
        Assert.Equal("local.pdf", Path.GetFileName(item.Source));
    }

    [Fact]
    public void FileThatGoesOnlineOnlyAfterPreviewIsNotReadOrMoved()
    {
        var plan = Organizer.Preview(Inbox);
        MarkOnlineOnly(Source);

        var result = Assert.Single(new MoveJournal(Store).Apply(plan));
        Assert.False(result.Moved);
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
        Assert.True(File.Exists(Source));
        Assert.False(File.Exists(Destination));
        var batch = new MoveJournal(Store).InspectLatest(Inbox)!;
        Assert.True(batch.Finished);
        Assert.Equal(0, batch.CanRestore);
    }

    [Fact]
    public void MovedFileThatGoesOnlineOnlyIsLeftForReviewNotDownloadedByUndo()
    {
        var journal = new MoveJournal(Store);
        Assert.True(Assert.Single(journal.Apply(Organizer.Preview(Inbox))).Moved);
        MarkOnlineOnly(Destination);

        var review = journal.InspectLatest(Inbox)!;
        Assert.Equal(RecoveryState.NeedsReview, Assert.Single(review.Entries).State);
        var after = journal.UndoLatest(Inbox, review.Id);
        Assert.Equal(0, after.CanRestore);
        Assert.True(File.Exists(Destination));
        Assert.False(File.Exists(Source));

        // Once the file is back on this PC, undo works as usual.
        File.SetAttributes(Destination, File.GetAttributes(Destination) & ~FileAttributes.Offline);
        Assert.Equal(0, journal.UndoLatest(Inbox, review.Id).NeedsReview);
        Assert.Equal("original", File.ReadAllText(Source));
    }

    [Fact]
    public void FilingPlanReportsOnlineOnlyInvoiceInsteadOfHashingIt()
    {
        string path = Path.Combine(Inbox, "scan.pdf");
        File.WriteAllText(path, "invoice");
        var invoice = new ConfirmedInvoice("scan.pdf", Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),
            "Contoso Ltd", "INV-7", "2026-03-04", "EUR", "10.00", false);
        MarkOnlineOnly(path);

        var plan = InvoiceFiling.Plan(Inbox, [invoice]);
        Assert.Equal(ReviewText.Format("DocSkippedSpecial"), plan.Problems["scan.pdf"]);
        Assert.True(Assert.Single(plan.Moves.Items).Conflict);
        Assert.DoesNotContain(new MoveJournal(Store).Apply(plan.Moves), r => r.Moved);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void ReconciliationSkipsOnlineOnlyDocument()
    {
        File.WriteAllText(Path.Combine(Inbox, "scan.txt"), "Invoice INV-7 Total: 10.00 EUR");
        MarkOnlineOnly(Path.Combine(Inbox, "scan.txt"));
        bool read = false;

        var batch = InvoiceReconciliation.Scan(Inbox, (_, _) => { read = true; return new InvoiceReview("scan.txt", [], []); });
        Assert.False(read);
        var skipped = Assert.Single(batch.Documents, d => d.Review.File == "scan.txt");
        Assert.Contains(ReviewText.Format("DocSkippedSpecial"), skipped.Review.Problems);
    }
}
