using LocalSearch.Core;
using Xunit;

namespace LocalSearch.Tests;

public sealed class PageEvidenceTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("page-evidence-").FullName;
    public void Dispose() => Directory.Delete(root, true);

    private static OcrLine Line(params string[] words) => new([.. words.Select((w, i) => new OcrWord(w, i * 100, 50, 90, 20))]);

    [Theory]
    [InlineData("A81-3813", "Serial", "A81-3813")]
    [InlineData("a81 3813", "Serial", "A81-3813")]
    [InlineData("A813813", "Serial:", "A81", "-", "3813")]
    [InlineData("INV-2026-004571", "Ref", "INV/2026/004571.")]
    public void ExactIgnoresCaseSpacesAndPunctuation(string query, params string[] words)
    {
        var found = IdMatcher.Find(Line(words), query);
        Assert.Equal(MatchKind.Exact, Assert.Single(found).Kind);
    }

    [Theory]
    [InlineData("A81-3813", "XA81-3813")]   // starts inside a longer ID
    [InlineData("A81-3813", "A81-38135")]   // continues past the ID
    [InlineData("A81-3813", "A81-3873")]    // different digit that OCR does not confuse
    public void DoesNotMatchInsideOtherIdsOrDifferentIds(string query, string word) => Assert.Empty(IdMatcher.Find(Line("Serial", word), query));

    [Fact]
    public void OcrConfusionsAreAFlaggedSeparateTier()
    {
        var found = IdMatcher.Find(Line("ABI-38l3"), "A81-3813");
        Assert.Equal(MatchKind.OcrTolerant, Assert.Single(found).Kind);
        Assert.Equal(MatchKind.OcrTolerant, Assert.Single(IdMatcher.Find(Line("SN", "0B-1Z"), "ob-12")).Kind);
        Assert.Throws<ArgumentException>(() => IdMatcher.Find(Line("x"), "a-1"));
    }

    [Theory]
    [InlineData("EVK 391-3722", "EVIC", "391-3722")]      // K split into IC
    [InlineData("DKY 265-7021", "DI<Y", "265-7021")]      // K split into I<
    [InlineData("VHU 246-5318", "VI-IU", "246-5318")]     // H split into I-I
    [InlineData("INV-2025-990611", "NV-2025-990611")]     // thin leading I lost
    [InlineData("AM-2025-4471", "Arn-2025-4471")]         // m read as rn
    [InlineData("AB-2025-4471", "AB-2025-44I71")]         // extra thin stroke
    public void OneKnownOcrSlipIsAFlaggedTolerantMatch(string query, params string[] words)
    {
        var found = IdMatcher.Find(Line(["Ref", .. words]), query);
        Assert.Equal(MatchKind.OcrTolerant, Assert.Single(found).Kind);
    }

    [Theory]
    [InlineData("INV-2025-990611", "NV-2025-990617")]     // slip plus a different digit: two differences
    [InlineData("INV-2025-990611", "INV-2025-990671")]    // a different digit only
    [InlineData("EVK 391-3722", "EVIC", "391-3772")]
    [InlineData("AB-47", "A-47")]                         // too short to tolerate a slip
    [InlineData("INV-2025-990611", "XNV-2025-990611")]    // not a thin stroke
    public void SlipsNeverReachADifferentIdentifier(string query, params string[] words) =>
        Assert.Empty(IdMatcher.Find(Line(["Ref", .. words]), query));

    [Fact]
    public void OnePrintedIdentifierGivesOneHit() =>
        Assert.Equal(MatchKind.Exact, Assert.Single(IdMatcher.Find(Line("Ref", "INV-2025-990611", "and", "INV-2025-990643"), "INV-2025-990611")).Kind);

    /// <summary>
    /// Known trade-off: an ID that differs only by a missing I, l or 1 looks exactly like an OCR dropout, so it is
    /// shown — as OCR-tolerant, after the exact hit — rather than silently hidden. The user decides from the page image.
    /// </summary>
    [Fact]
    public void IdMissingOnlyAThinStrokeIsShownAsTolerantAfterExact()
    {
        var found = IdMatcher.Find(Line("Ref", "INV-2025-990611", "and", "INV-2025-99061"), "INV-2025-990611");
        Assert.Equal([MatchKind.Exact, MatchKind.OcrTolerant], found.Select(f => f.Kind));
    }

    [Fact]
    public void HitBoxCoversOnlyTheMatchedWordsRelativeToThePage()
    {
        var page = new PageText(2, 1000, 500, [Line("Serial:", "A81", "-", "3813", "issued")]);
        var hit = Assert.Single(IdMatcher.Search("scan.pdf", "abc", page, "A813813"));
        Assert.Equal(2, hit.Page);
        Assert.Equal("A81 - 3813", hit.ReadAs);
        Assert.Equal(new PageBox(0.1, 0.1, 0.39, 0.14), hit.Box);
    }

    [Fact]
    public void ExactHitsRankBeforeTolerantOnesAndCoverageNamesGaps()
    {
        var hits = EvidenceReport.Rank([
            new("b.pdf", "2", 1, MatchKind.OcrTolerant, "x", default),
            new("a.pdf", "1", 3, MatchKind.Exact, "x", default),
        ]);
        Assert.Equal(MatchKind.Exact, hits[0].Kind);

        var full = new FileCoverage("a.pdf", "1", 2, [new(1, PageState.Read), new(2, PageState.Read)]);
        Assert.EndsWith("Every page was searched.", EvidenceReport.Summary([full]));
        var partial = new FileCoverage("b.pdf", "2", 2, [new(1, PageState.Read), new(2, PageState.Failed, "decode error")]);
        var cloud = new FileCoverage("c.pdf", null, null, [], "stored only in the cloud; not downloaded");
        string summary = EvidenceReport.Summary([full, partial, cloud]);
        Assert.Contains("4 pages: 3 read, 0 with no recognisable text, 1 failed; 1 document not searched.", summary);
        Assert.EndsWith("Results cover only the pages read.", summary);
    }

    [Fact]
    public void CitationCsvIsNewFileWithHashPageAndGapsAndNeutralisedFormulas()
    {
        string path = Path.Combine(root, "citations.csv");
        var hits = new[] { new PageHit("=evil.pdf", "ab12", 4, MatchKind.Exact, "A81-3813", new(0.1, 0.2, 0.3, 0.25)) };
        var coverage = new[] { new FileCoverage("=evil.pdf", "ab12", 5, [.. Enumerable.Range(1, 4).Select(p => new PageStatus(p, PageState.Read)), new PageStatus(5, PageState.NoText)]) };
        EvidenceReport.WriteCsv(path, "A81-3813", hits, coverage);
        string csv = File.ReadAllText(path);
        Assert.Contains("A81-3813,exact,'=evil.pdf,4,ab12,\"0.1000,0.2000,0.3000,0.2500\",A81-3813", csv);
        Assert.Contains("page 5: no text recognised", csv);
        Assert.Throws<IOException>(() => EvidenceReport.WriteCsv(path, "x", hits, coverage));
    }

    [Fact]
    public void CacheRoundTripsAndIsKeyedByContentAndEngine()
    {
        var cache = new OcrCache(Path.Combine(root, "cache"));
        var pages = new[] { new PageText(1, 2125, 2750, [Line("Serial", "A81-3813")]), new PageText(2, 2125, 2750, []) };
        Assert.Null(cache.Load("aa", "winocr-en-US"));
        cache.Save("aa", "winocr-en-US", pages);
        var loaded = cache.Load("aa", "winocr-en-US")!;
        Assert.Equal(2, loaded.Count);
        Assert.Equal("A81-3813", loaded[0].Lines[0].Words[1].Text);
        Assert.Equal(pages[0].Lines[0].Words[1], loaded[0].Lines[0].Words[1]);
        Assert.Empty(loaded[1].Lines);
        Assert.Null(cache.Load("bb", "winocr-en-US"));
        Assert.Null(cache.Load("aa", "winocr-de-DE"));

        File.WriteAllText(Directory.GetFiles(cache.Directory).Single(), "{not json");
        Assert.Null(cache.Load("aa", "winocr-en-US"));
        Assert.Equal(1, cache.Clear());
    }

    [Fact]
    public async Task ScopeSkipsCloudOnlyFilesWithoutReadingThemAndListsSubfolderGaps()
    {
        File.WriteAllText(Path.Combine(root, "local.pdf"), "x");
        string cloud = Path.Combine(root, "cloud.pdf");
        File.WriteAllText(cloud, "x");
        File.SetAttributes(cloud, FileAttributes.Offline);
        File.WriteAllText(Path.Combine(root, "notes.docx"), "x");
        Directory.CreateDirectory(Path.Combine(root, "2025"));
        File.WriteAllText(Path.Combine(root, "2025", "old.tif"), "x");

        var read = new List<string>();
        var result = await ScannedSearch.RunAsync(root, includeSubfolders: false, "A81-3813", (path, _) =>
        {
            read.Add(Path.GetFileName(path));
            return Task.FromResult(new DocumentResult(new(path, "h", 1, [new(1, PageState.Read)]), [new PageText(1, 100, 100, [Line("A81-3813")])]));
        });
        Assert.Equal(["local.pdf"], read);
        Assert.Equal("local.pdf", Assert.Single(result.Hits).File);
        Assert.Contains(result.Coverage, c => c.File == "cloud.pdf" && c.Skipped == "stored only in the cloud; not downloaded");

        read.Clear();
        await ScannedSearch.RunAsync(root, includeSubfolders: true, "A81-3813", (path, _) =>
        {
            read.Add(Path.GetRelativePath(root, path));
            return Task.FromResult(new DocumentResult(new(path, "h", 0, []), []));
        });
        Assert.Equal([Path.Combine("2025", "old.tif"), "local.pdf"], read.Order(StringComparer.Ordinal));
        File.SetAttributes(cloud, FileAttributes.Normal);
    }
}
