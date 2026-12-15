using System.Text;
using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

public sealed class InvoiceReconciliationTests : IDisposable
{
    private const string Valid = "Supplier: Example Co\nInvoice ID: INV-1\nDate: 2026-12-12\nCurrency: USD\nTotal: 123.45";
    private readonly string root = Path.Combine(Path.GetTempPath(), "foundry-invoice-" + Guid.NewGuid().ToString("N"));
    public InvoiceReconciliationTests() => Directory.CreateDirectory(root);
    private string Add(string name, string value)
    {
        string path = Path.Combine(root, name);
        File.WriteAllText(path, value);
        return path;
    }

    [Fact]
    public void DistinguishesByteCopiesFromConflictingInvoiceIdentities()
    {
        Add("a.txt", Valid);
        Add("b.txt", Valid);
        Add("c.txt", Valid.Replace("123.45", "222.22"));
        Add("d.txt", Valid.Replace("INV-1", "INV-2"));
        var batch = InvoiceReconciliation.Scan(root);
        Assert.Equal(2, batch.DuplicateCount);
        Assert.Equal(3, batch.ConflictCount);
        Assert.Equal(3, batch.ReviewCount);
        Assert.Collection(batch.Documents,
            a => { Assert.True(a.ExactDuplicate); Assert.True(a.IdentityConflict); },
            b => { Assert.True(b.ExactDuplicate); Assert.True(b.IdentityConflict); },
            c => { Assert.False(c.ExactDuplicate); Assert.True(c.IdentityConflict); },
            d => Assert.Equal("PARSED_UNVERIFIED", d.Status));
        Assert.Equal(batch.Documents[0].Sha256, batch.Documents[1].Sha256);
        Assert.NotEqual(batch.Documents[0].Sha256, batch.Documents[2].Sha256);
    }

    [Fact]
    public void ReportsUnsupportedAndMalformedFilesWithoutGuessingOrMoving()
    {
        Add("scan.pdf", "synthetic opaque document");
        Add("copy.pdf", "synthetic opaque document");
        Add("unknown.exe", "not an invoice");
        File.WriteAllBytes(Path.Combine(root, "bad.txt"), [0xFF, 0xFE]);
        var batch = InvoiceReconciliation.Scan(root);
        Assert.Equal(4, batch.ReviewCount);
        Assert.Equal(2, batch.DuplicateCount);
        Assert.All(batch.Documents, d => Assert.True(d.RequiresReview));
        Assert.Null(batch.Documents.Single(d => d.Review.File == "unknown.exe").Sha256);
        Assert.NotNull(batch.Documents.Single(d => d.Review.File == "bad.txt").Sha256);
        Assert.Empty(batch.Documents.Single(d => d.Review.File == "scan.pdf").Review.Evidence);
        Assert.Equal(4, Directory.EnumerateFiles(root).Count());
    }

    [Fact]
    public void InvalidRequiredFieldStillParticipatesInIdentityReview()
    {
        Add("a.txt", Valid);
        Add("b.txt", Valid.Replace("2026-12-12", "12/11/26"));
        var batch = InvoiceReconciliation.Scan(root);
        Assert.All(batch.Documents, d => Assert.True(d.IdentityConflict));
    }

    [Fact]
    public void EmptyFolderHasNoInventedRows()
    {
        var batch = InvoiceReconciliation.Scan(root);
        Assert.Empty(batch.Documents);
        Assert.Equal(0, batch.ReviewCount);
        using var writer = new StringWriter();
        ReconciliationCsv.Write(batch, writer);
        Assert.Single(writer.ToString().Split("\r\n", StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void FileLimitFailsRatherThanSilentlyDroppingRows()
    {
        for (int i = 0; i <= InvoiceReconciliation.MaxFiles; i++) Add($"item-{i}.txt", "");
        Assert.Throws<ArgumentException>(() => InvoiceReconciliation.Scan(root));
    }

    [Fact]
    public void OversizedFileIsNotRead()
    {
        string path = Path.Combine(root, "big.pdf");
        using (var stream = File.Create(path)) stream.SetLength(InvoiceReconciliation.MaxFileBytes + 1);
        var doc = Assert.Single(InvoiceReconciliation.Scan(root).Documents);
        Assert.True(doc.RequiresReview);
        Assert.Null(doc.Sha256);
        Assert.Contains("64 MiB", Assert.Single(doc.Issues()));
    }

    [Fact]
    public void CsvQuotesDataAndNeutralizesSpreadsheetFormulas()
    {
        Add("a,quote.txt", Valid.Replace("Example Co", "=HYPERLINK(\"example\")"));
        Add("skipped.bin", "not supported");
        using var writer = new StringWriter();
        ReconciliationCsv.Write(InvoiceReconciliation.Scan(root), writer);
        string csv = writer.ToString();
        Assert.Contains("\"a,quote.txt\"", csv);
        Assert.Contains("\"'=HYPERLINK(\"\"example\"\")\"", csv);
        Assert.Contains("\"skipped.bin\"", csv);
        Assert.Contains("\"REVIEW_REQUIRED\"", csv);
        Assert.Contains("\"PARSED_UNVERIFIED\"", csv);
        Assert.Contains("L5 Total: 123.45", csv);
        Assert.DoesNotContain(root, csv);
    }

    [Fact]
    public void ExportDoesNotOverwriteExistingReportsOrSources()
    {
        string source = Add("invoice.txt", Valid);
        string output = Path.Combine(root, "report.csv");
        var batch = InvoiceReconciliation.Scan(root);
        Assert.Equal(output, ReconciliationCsv.SaveNew(batch, output));
        byte[] original = File.ReadAllBytes(output);
        Assert.Throws<IOException>(() => ReconciliationCsv.SaveNew(batch, output));
        Assert.True(original.SequenceEqual(File.ReadAllBytes(output)));
        Assert.Equal(Valid, File.ReadAllText(source));
        Assert.Empty(Directory.EnumerateFiles(root, "*.tmp"));
    }

    [Fact]
    public void CancellationDoesNotReturnPartialBatch()
    {
        Add("invoice.txt", Valid);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => InvoiceReconciliation.Scan(root, cancellation.Token));
    }

    private static InvoiceReview Fake(string path, CancellationToken _) =>
        InvoiceTextExtractor.Extract(Path.GetFileName(path), [new TextRow(1, 1, "Invoice No: A-77"), new TextRow(1, 2, "Date: 2026-03-14"), new TextRow(1, 3, "Total: 50.00 EUR")]);

    [Fact]
    public void DocumentReaderRunsOnlyForPdfAndImagesAndFlagsSameInvoiceInDifferentFiles()
    {
        File.WriteAllBytes(Path.Combine(root, "mail.pdf"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(root, "scan.png"), [4, 5, 6]);
        Add("note.txt", Valid);
        var called = new List<string>();
        var batch = InvoiceReconciliation.Scan(root, (p, t) => { called.Add(Path.GetFileName(p)); return Fake(p, t); });
        Assert.Equal(["mail.pdf", "scan.png"], called.Order());
        var pdf = batch.Documents.Single(d => d.Review.File == "mail.pdf");
        Assert.True(pdf.SameInvoiceOtherFile);
        Assert.True(batch.Documents.Single(d => d.Review.File == "scan.png").SameInvoiceOtherFile);
        Assert.False(batch.Documents.Single(d => d.Review.File == "note.txt").SameInvoiceOtherFile);
        Assert.Equal("A-77", pdf.Review.ValueOf("Invoice ID"));
        Assert.Contains(pdf.Issues(), i => i.StartsWith("Same invoice ID, date and total", StringComparison.Ordinal));
    }

    /// <summary>From the real app run: on the scan only one OCR pass read the ID, which hid the duplicate.</summary>
    [Fact]
    public void SameInvoiceFlagUsesUnconfirmedCandidateWhenOnlyOnePassReadTheId()
    {
        File.WriteAllBytes(Path.Combine(root, "mail.pdf"), [1]);
        File.WriteAllBytes(Path.Combine(root, "scan.png"), [2]);
        var batch = InvoiceReconciliation.Scan(root, (p, t) =>
        {
            var both = Fake(p, t);
            if (!p.EndsWith(".png", StringComparison.Ordinal)) return both;
            var onePass = InvoiceTextExtractor.Extract(Path.GetFileName(p), [new TextRow(1, 2, "Date: 2026-03-14"), new TextRow(1, 3, "Total: 50.00 EUR")]);
            return InvoiceTextExtractor.Agree(both, onePass);
        });
        var scan = batch.Documents.Single(d => d.Review.File == "scan.png");
        Assert.Null(scan.Review.ValueOf("Invoice ID"));
        Assert.True(scan.SameInvoiceOtherFile);
        Assert.True(batch.Documents.Single(d => d.Review.File == "mail.pdf").SameInvoiceOtherFile);
    }

    [Fact]
    public void ReaderResultIsDiscardedWhenFileChangesDuringRead()
    {
        string pdf = Path.Combine(root, "a.pdf");
        File.WriteAllBytes(pdf, [1, 2, 3]);
        // Content writes are blocked while the scan holds its read handle (FileShare.Read); a metadata change is not.
        var blocked = InvoiceReconciliation.Scan(root, (p, t) => { File.AppendAllText(p, "x"); return Fake(p, t); });
        Assert.Contains(blocked.Documents.Single().Issues(), i => i.Contains("unreadable", StringComparison.Ordinal));
        Assert.Equal(3, new FileInfo(pdf).Length);
        var batch = InvoiceReconciliation.Scan(root, (p, t) => { File.SetLastWriteTimeUtc(p, DateTime.UtcNow.AddMinutes(-5)); return Fake(p, t); });
        var doc = Assert.Single(batch.Documents);
        Assert.Null(doc.Review.ValueOf("Total"));
        Assert.Contains(doc.Issues(), i => i.Contains("changed while its text was read", StringComparison.Ordinal));
    }

    [Fact]
    public void UnreadableDocumentBecomesReviewRowWithFingerprint()
    {
        File.WriteAllBytes(Path.Combine(root, "locked.pdf"), [9]);
        var doc = Assert.Single(InvoiceReconciliation.Scan(root, (_, _) => throw new IOException("Password-protected PDF.")).Documents);
        Assert.NotNull(doc.Sha256);
        Assert.Contains(doc.Issues(), i => i.Contains("Password-protected", StringComparison.Ordinal));
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
