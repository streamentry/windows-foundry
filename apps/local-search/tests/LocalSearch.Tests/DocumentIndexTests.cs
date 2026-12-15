using LocalSearch.Core;
using Xunit;

namespace LocalSearch.Tests;

public sealed class IdMatcherTests
{
    [Theory]
    [InlineData("Invoice reference: INV-2026-0081 paid", "inv-2026-0081", MatchKind.Exact)]
    [InlineData("Invoice reference: INV-2026-0081 paid", "INV20260081", MatchKind.SameId)]
    [InlineData("Serial number: SN 9RDE-YL22", "sn9rdeyl22", MatchKind.SameId)]
    [InlineData("Contract: CTR/79/Ø7Ø acceptance", "CTR/79/070", MatchKind.PossibleMisread)]
    [InlineData("Purchase order: PO-7788()8 parts", "PO-778808", MatchKind.PossibleMisread)]
    [InlineData("Invoice reference: INV-2O26-OO81", "INV-2026-0081", MatchKind.PossibleMisread)]
    // Measured Windows OCR readings (2026-12-16): 8 read as S, a separator read as a stroke, I read as [.
    [InlineData("Invoice reference: INV-2026-S555 period", "INV-2026-8555", MatchKind.PossibleMisread)]
    [InlineData("Serial number: SN 9.NTZ-VS9A must", "SN 9NTZ-V89A", MatchKind.PossibleMisread)]
    [InlineData("Contract: CTR140/802 to applies", "CTR/40/802", MatchKind.PossibleMisread)]
    [InlineData("Contract: CTR/40,t802 to applies", "CTR/40/802", MatchKind.PossibleMisread)]
    [InlineData("Invoice reference: [NV-2026-1756 be", "INV-2026-1756", MatchKind.PossibleMisread)]
    public void MatchesHowScannedIdsAreActuallyRead(string line, string query, MatchKind kind) =>
        Assert.Equal(kind, IdMatcher.Find(line, query)?.Kind);

    [Theory]
    [InlineData("Ref INV-2026-0082", "INV-2026-0081")]      // a different document, one digit apart
    [InlineData("Ref INV-2026-00812", "INV-2026-0081")]     // longer ID containing the query
    [InlineData("Ref XINV-2026-0081", "INV-2026-0081")]
    [InlineData("PO-778806", "PO-778808")]
    [InlineData("Ref INV-2026-5555", "INV-2026-8555")]      // a printed 5 is never an 8; only the letter S may be
    [InlineData("Contract: CTR/40/1802", "CTR/40/802")]     // a 1 after a real separator is a digit: longer ID
    [InlineData("Contract: CTR/40/8O2X", "CTR/40/802")]
    public void NeverMatchesNearMissOrLongerIds(string line, string query) => Assert.Null(IdMatcher.Find(line, query));

    [Fact]
    public void OneOffReadingReportsWhereItDiffers()
    {
        Assert.Equal(3, IdMatcher.FindNear("Ref INV-6026-8741 includes", "INV-2026-8741")?.Offset); // I,N,V,[2]
        Assert.Null(IdMatcher.FindNear("Ref INV-6026-8745 includes", "INV-2026-8741")); // two off
        Assert.Null(IdMatcher.FindNear("Ref CTR/40/81", "CTR/40/80"));                  // 7 characters: too short to combine
        Assert.Equal(7, IdMatcher.FindNear("Ref PO-469005", "PO-469000")?.Offset);       // 8 characters: may be combined
    }

    [Fact]
    public void ShortKeysAreNotFoldedForMisreads() => Assert.Null(IdMatcher.Find("Room B1", "81"));

    [Fact]
    public void ReportsWhereTheMatchIsSoItCanBeShown()
    {
        const string line = "Serial number: SN 9RDE-YL22 shipped";
        var m = IdMatcher.Find(line, "SN9RDEYL22")!.Value;
        Assert.Equal("SN 9RDE-YL22", line.Substring(m.Start, m.Length));
    }
}

public sealed class DocumentIndexTests : IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "foundry-docindex-" + Guid.NewGuid().ToString("N"))).FullName;
    private readonly string store;
    private int reads;

    public DocumentIndexTests() => store = Path.Combine(root + "-store", "index.txt");

    public void Dispose()
    {
        Directory.Delete(root, true);
        if (Directory.Exists(Path.GetDirectoryName(store))) Directory.Delete(Path.GetDirectoryName(store)!, true);
    }

    // Stands in for OCR: the "scan" file holds its page texts separated by form feeds.
    private IReadOnlyList<IReadOnlyList<string>> FakeScans(string path, CancellationToken token)
    {
        reads++;
        string text = File.ReadAllText(path);
        if (text == "broken") throw new IOException("could not be read");
        return text.Split('\f').Select(p => (IReadOnlyList<string>)p.Split('\n')).ToArray();
    }

    private string Write(string relative, string text)
    {
        string path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void FindsIdsByPageAndLineAcrossSubfolders()
    {
        Write(Path.Combine("2024", "contracts.pdf"), "cover page\fintro\nInvoice reference: INV-2026-0081\fend");
        Write("notes.txt", "see INV-2026-0082");
        var index = DocumentIndex.For(root);
        var coverage = index.Update(FakeScans);
        var hit = Assert.Single(index.Search("INV-2026-0081").Hits);
        Assert.Equal((Path.Combine("2024", "contracts.pdf"), 2, 2, MatchKind.Exact), (hit.File, hit.Page, hit.Line, hit.Kind));
        Assert.Equal(2, coverage.Files);
        Assert.Equal(4, coverage.Pages);
        Assert.True(coverage.Complete);
    }

    [Fact]
    public void PiecesTogetherAnIdFromReadingsDamagedInDifferentPlaces()
    {
        // Measured on one OCR page: no reading is clean, but each is wrong somewhere else.
        Write("a.pdf", "Ref INV-6026-8741 includes\nInvoice reference: INV-2026-8745 service");
        var index = DocumentIndex.For(root);
        index.Update(FakeScans);
        var hit = Assert.Single(index.Search("INV-2026-8741").Hits);
        Assert.Equal((MatchKind.PageConsensus, 1, 1), (hit.Kind, hit.Page, hit.Line));
    }

    [Fact]
    public void ANearMissIdWrongInTheSamePlaceEveryTimeIsNotPiecedTogether()
    {
        // A different invoice, INV-2026-8745, read twice (once damaged): it differs from the query at the same place.
        Write("a.pdf", "Ref INV-2026-8745 includes\nInvoice reference: INV-2O26-8745 service");
        var index = DocumentIndex.For(root);
        index.Update(FakeScans);
        Assert.Empty(index.Search("INV-2026-8741").Hits);
    }

    [Fact]
    public void RanksExactBeforeSameIdBeforeMisread()
    {
        Write("a.pdf", "INV-2O26-0081");
        Write("b.pdf", "INV 2026 0081");
        Write("c.pdf", "INV-2026-0081");
        var index = DocumentIndex.For(root);
        index.Update(FakeScans);
        Assert.Equal(["c.pdf", "b.pdf", "a.pdf"], index.Search("INV-2026-0081").Hits.Select(h => h.File));
    }

    [Fact]
    public void SavedIndexReadsOnlyNewOrChangedDocuments()
    {
        Write("a.pdf", "PO-778808");
        string b = Write("b.pdf", "PO-111111");
        var first = DocumentIndex.For(root);
        first.Update(FakeScans);
        first.Save(store);
        Assert.Equal(2, reads);

        File.WriteAllText(b, "PO-222222 changed");
        File.SetLastWriteTimeUtc(b, DateTime.UtcNow.AddMinutes(1));
        Write("c.pdf", "PO-333333");
        var second = DocumentIndex.Load(root, store);
        var coverage = second.Update(FakeScans);
        Assert.Equal((2, 1), (coverage.Read, coverage.Reused));
        Assert.Equal(4, reads);
        Assert.Single(second.Search("PO-222222").Hits);
        Assert.Empty(second.Search("PO-111111").Hits);
        Assert.Single(second.Search("PO-778808").Hits);
    }

    [Fact]
    public void UnreadableDocumentsStayVisibleAndAreRetried()
    {
        Write("bad.pdf", "broken");
        var index = DocumentIndex.For(root);
        var coverage = index.Update(FakeScans);
        Assert.Contains(coverage.Failed, f => f.StartsWith("bad.pdf: could not be read", StringComparison.Ordinal));
        index.Save(store);
        DocumentIndex.Load(root, store).Update(FakeScans);
        Assert.Equal(2, reads);
    }

    [Fact]
    public void WithoutAScanReaderPdfsAreReportedNotSilentlyMissing()
    {
        Write("scan.pdf", "INV-1");
        var coverage = DocumentIndex.For(root).Update(null);
        Assert.Contains(coverage.Failed, f => f.Contains("not available", StringComparison.Ordinal));
    }

    [Fact]
    public void RemovedDocumentsLeaveTheIndex()
    {
        string a = Write("a.pdf", "PO-778808");
        var index = DocumentIndex.For(root);
        index.Update(FakeScans);
        File.Delete(a);
        var coverage = index.Update(FakeScans);
        Assert.Equal(1, coverage.Removed);
        Assert.Empty(index.Search("PO-778808").Hits);
    }

    [Fact]
    public void CancelledUpdateKeepsWhatWasRead()
    {
        Write("a.pdf", "PO-778808");
        Write("b.pdf", "PO-999999");
        var index = DocumentIndex.For(root);
        using var cts = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() => index.Update((p, t) => { var r = FakeScans(p, t); cts.Cancel(); return r; }, null, cts.Token));
        Assert.Single(index.Files);
    }

    [Fact]
    public void IndexForAnotherFolderOrDamagedFileIsIgnored()
    {
        Write("a.pdf", "PO-778808");
        var index = DocumentIndex.For(root);
        index.Update(FakeScans);
        index.Save(store);
        string other = Directory.CreateDirectory(root + "-other").FullName;
        try { Assert.Empty(DocumentIndex.Load(other, store).Files); }
        finally { Directory.Delete(other); }
        File.WriteAllText(store, "DOCUMENT-FINDER-INDEX 1\nR\t" + root.Replace("\\", "\\\\") + "\nF\tbroken");
        Assert.Empty(DocumentIndex.Load(root, store).Files);
    }

    [Fact]
    public void TextWithTabsAndNewlinesSurvivesSaving()
    {
        Write("odd.txt", "col1\tINV-77 x\\y");
        var index = DocumentIndex.For(root);
        index.Update(null);
        index.Save(store);
        var hit = Assert.Single(DocumentIndex.Load(root, store).Search("INV-77").Hits);
        Assert.Equal("col1\tINV-77 x\\y", hit.Text);
    }
}
