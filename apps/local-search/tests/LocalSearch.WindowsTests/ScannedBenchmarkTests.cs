using System.Diagnostics;
using LocalSearch.Core;
using LocalSearch.Windows;
using Xunit;
using Xunit.Abstractions;

namespace LocalSearch.WindowsTests;

public sealed class ScannedBenchmarkTests(ITestOutputHelper log) : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("scanned-bench-").FullName;
    public void Dispose() => Directory.Delete(root, true);

    private string Folder => Directory.CreateDirectory(Path.Combine(root, "archive")).FullName;
    private OcrCache Cache => new(Path.Combine(root, "cache"));

    /// <summary>
    /// Brief 06 benchmark, synthetic version: 40 scanned documents (PDF and multi-page TIFF, no text layer), 100 planted
    /// identifiers each printed once, 50 near-miss identifiers (one digit changed) elsewhere, 100 queries typed in a
    /// different format from the print. Gates: recall@10 ≥ 95%, every retrieved hit's page and box is where the ID was
    /// printed, and no hit of any kind on a near-miss.
    /// </summary>
    /// <param name="seed">60006 is the development corpus the OCR-slip rules were derived from; 61234 was generated
    /// only after those rules were fixed, as a held-out check.</param>
    [Theory]
    [InlineData(60006)]
    [InlineData(61234)]
    public async Task HundredIdentifierTasksOverScannedArchive(int seed)
    {
        var random = new Random(seed);
        var truths = Enumerable.Range(0, 100).Select(_ => ScanFixtures.NewId(random)).Distinct().Take(100).ToList();
        Assert.Equal(100, truths.Count);
        var nearMisses = truths.Take(50).Select(id => ScanFixtures.NearMiss(id, random)).ToList();

        // Lay out 40 documents of 1–4 pages; at most 3 identifiers per page.
        var docs = Enumerable.Range(0, 40).Select(d => (Name: d % 7 == 6 ? $"scan-{d:00}.tif" : $"scan-{d:00}.pdf", Pages: random.Next(1, 5))).ToList();
        var slots = docs.SelectMany((doc, d) => Enumerable.Range(1, doc.Pages).Select(p => (Doc: d, Page: p))).ToList();
        var assigned = slots.ToDictionary(s => s, _ => new List<(string Label, string Id, bool Truth)>());
        string[] labels = ["Serial No.", "Invoice ref", "Part number", "Contract", "Asset tag", "Policy"];
        foreach (var (id, truth) in truths.Select(t => (t, true)).Concat(nearMisses.Select(n => (n, false))))
        {
            var free = slots.Where(s => assigned[s].Count < 3).ToList();
            assigned[free[random.Next(free.Count)]].Add((labels[random.Next(labels.Length)], id, truth));
        }

        var planted = new List<Planted>();
        var nearMissBoxes = new List<Planted>();
        int pageCount = 0;
        for (int d = 0; d < docs.Count; d++)
        {
            var jpegs = new List<byte[]>();
            for (int p = 1; p <= docs[d].Pages; p++)
            {
                var ids = assigned[(d, p)];
                var (jpeg, boxes) = ScanFixtures.RenderPage(new([.. ids.Select(i => (i.Label, i.Id))]), random);
                jpegs.Add(jpeg);
                for (int i = 0; i < ids.Count; i++)
                    (ids[i].Truth ? planted : nearMissBoxes).Add(new(ids[i].Id, docs[d].Name, p, boxes[i]));
                pageCount++;
            }
            File.WriteAllBytes(Path.Combine(Folder, docs[d].Name), docs[d].Name.EndsWith(".tif", StringComparison.Ordinal) ? ScanFixtures.Tiff(jpegs) : ScanFixtures.Pdf(jpegs));
        }

        // Read every document once (OCR), as the first search would.
        var reader = new ScannedReader(Cache);
        var documents = new List<(string Name, DocumentResult Result)>();
        var clock = Stopwatch.StartNew();
        foreach (var doc in docs) documents.Add((doc.Name, await reader.ReadAsync(Path.Combine(Folder, doc.Name), CancellationToken.None)));
        double ocrSeconds = clock.Elapsed.TotalSeconds;
        Assert.All(documents, d => Assert.True(d.Result.Coverage.Complete, $"{d.Name}: {d.Result.Coverage.Skipped} {string.Join(';', d.Result.Coverage.Pages.Where(p => p.State == PageState.Failed).Select(p => p.Reason))}"));
        Assert.Equal(pageCount, documents.Sum(d => d.Result.Pages.Count));

        int found = 0, foundExact = 0, wrongPlace = 0, nearMissHits = 0, otherWrong = 0;
        var misses = new List<string>();
        clock.Restart();
        for (int q = 0; q < planted.Count; q++)
        {
            var truth = planted[q];
            string query = (q % 3) switch
            {
                0 => truth.Id,
                1 => new string([.. truth.Id.Where(char.IsLetterOrDigit)]),
                _ => truth.Id.ToLowerInvariant().Replace('-', ' '),
            };
            var hits = EvidenceReport.Rank(documents.SelectMany(d => d.Result.Pages.SelectMany(p => IdMatcher.Search(d.Name, d.Result.Coverage.Sha256!, p, query))));
            bool atTruth(PageHit h) => h.File == truth.File && h.Page == truth.Page && Overlaps(h.Box, truth.Box);
            var top = hits.Take(10).ToList();
            if (top.Any(atTruth)) { found++; if (top.Any(h => atTruth(h) && h.Kind == MatchKind.Exact)) foundExact++; }
            else
            {
                var page = documents.Single(d => d.Name == truth.File).Result.Pages.Single(p => p.Page == truth.Page);
                string readThere = string.Join(" / ", page.Lines.Where(l => l.Words.Any(w => Overlaps(new(w.X / page.Width, w.Y / page.Height, (w.X + w.Width) / page.Width, (w.Y + w.Height) / page.Height), truth.Box)))
                    .Select(l => string.Join(" ", l.Words.Select(w => w.Text))));
                misses.Add($"{truth.Id} ({truth.File} p{truth.Page}) query '{query}': {(hits.Count == 0 ? "no hits" : string.Join(" | ", hits.Take(3).Select(h => $"{h.File} p{h.Page} {h.Kind} '{h.ReadAs}'")))}; OCR read there: '{readThere}'");
            }
            foreach (var h in hits.Where(h => !atTruth(h)))
            {
                if (h.File == truth.File && h.Page == truth.Page) wrongPlace++;
                else if (nearMissBoxes.Any(n => n.File == h.File && n.Page == h.Page && Overlaps(h.Box, n.Box))) nearMissHits++;
                else otherWrong++;
            }
        }
        double querySeconds = clock.Elapsed.TotalSeconds;

        log.WriteLine($"Seed {seed}. Corpus: {docs.Count} documents ({docs.Count(d => d.Name.EndsWith(".tif", StringComparison.Ordinal))} TIFF), {pageCount} pages, {planted.Count} identifiers, {nearMissBoxes.Count} near-misses.");
        log.WriteLine($"OCR: {ocrSeconds:0.0} s ({1000 * ocrSeconds / pageCount:0} ms/page). 100 queries over cached text: {querySeconds * 1000:0} ms.");
        log.WriteLine($"Recall@10: {found}/{planted.Count} (exact tier {foundExact}); hits in the wrong place on the right page: {wrongPlace}; hits on near-misses: {nearMissHits}; other wrong hits: {otherWrong}.");
        foreach (var m in misses) log.WriteLine("  missed: " + m);

        Assert.True(found >= 95, $"recall@10 {found}/100 is below 95");
        Assert.Equal(0, wrongPlace);
        Assert.Equal(0, nearMissHits);
        Assert.Equal(0, otherWrong);
    }

    private static bool Overlaps(PageBox a, PageBox b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    [Fact]
    public async Task CoverageReportsBlankAndUnreadableDocumentsAndCacheFollowsContent()
    {
        var random = new Random(61);
        string id = "QX41-7730-K";
        var (page1, boxes) = ScanFixtures.RenderPage(new([("Serial No.", id)]), random);
        var (blank, _) = ScanFixtures.RenderPage(new([], Blank: true), random);
        string scan = Path.Combine(Folder, "scan.pdf");
        File.WriteAllBytes(scan, ScanFixtures.Pdf([page1, blank]));
        File.WriteAllText(Path.Combine(Folder, "broken.pdf"), "not a pdf");

        var reader = new ScannedReader(Cache);
        var result = await ScannedSearch.RunAsync(Folder, false, "qx41 7730 k", reader.ReadAsync);
        var hit = Assert.Single(result.Hits);
        Assert.Equal((1, MatchKind.Exact), (hit.Page, hit.Kind));
        Assert.True(Overlaps(hit.Box, boxes[0]));
        var scanned = result.Coverage.Single(c => c.File == "scan.pdf");
        Assert.Equal([PageState.Read, PageState.NoText], scanned.Pages.Select(p => p.State));
        Assert.False(scanned.FromCache);
        string broken = result.Coverage.Single(c => c.File == "broken.pdf").Skipped!;
        Assert.StartsWith("not a readable document (", broken);
        Assert.True(broken.Length > "not a readable document ()".Length, broken);
        Assert.EndsWith("Results cover only the pages read.", EvidenceReport.Summary(result.Coverage));

        // Same content: served from the cache. Changed content: read again, old text not used.
        Assert.True((await reader.ReadAsync(scan, CancellationToken.None)).Coverage.FromCache);
        File.WriteAllBytes(scan, ScanFixtures.Pdf([blank]));
        var changed = await reader.ReadAsync(scan, CancellationToken.None);
        Assert.False(changed.Coverage.FromCache);
        Assert.Empty((await ScannedSearch.RunAsync(Folder, false, id, reader.ReadAsync)).Hits);

        // The page shown to the user has the size the boxes refer to.
        var (_, width, height) = await ScannedReader.RenderAsync(scan, 1, CancellationToken.None);
        Assert.Equal((changed.Pages[0].Width, changed.Pages[0].Height), (width, height));
    }
}
