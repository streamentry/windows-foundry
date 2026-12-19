using LocalSearch.Core;
using Xunit;

namespace LocalSearch.Tests;

/// <summary>
/// Readings that Windows OCR actually produced on scanned test pages, recorded on the unmerged
/// products/document-finder-scans branch (2026-12-15/16, its own fixture, Windows OCR en-US) and replayed here
/// against this app's matcher. Each line is split into words at spaces, as OCR returns them.
/// </summary>
public sealed class MeasuredReadingsTests
{
    private static OcrLine Line(string text) => new([.. text.Split(' ').Select((w, i) => new OcrWord(w, i * 100, 50, 90, 20))]);

    private static MatchKind? Kind(string line, string query) => IdMatcher.Find(Line(line), query) is [var first, ..] ? first.Kind : null;

    [Theory]
    [InlineData("Invoice reference: INV-2026-0081 paid", "inv-2026-0081", MatchKind.Exact)]
    [InlineData("Invoice reference: INV-2026-0081 paid", "INV20260081", MatchKind.Exact)]
    [InlineData("Serial number: SN 9RDE-YL22", "sn9rdeyl22", MatchKind.Exact)]
    [InlineData("Invoice reference: INV-2O26-OO81", "INV-2026-0081", MatchKind.OcrTolerant)]
    [InlineData("Contract: CTR/79/Ø7Ø acceptance", "CTR/79/070", MatchKind.OcrTolerant)]   // zero read as Ø
    [InlineData("Purchase order: PO-7788()8 parts", "PO-778808", MatchKind.OcrTolerant)]   // zero read as ()
    [InlineData("Invoice reference: INV-2026-S555 period", "INV-2026-8555", MatchKind.OcrTolerant)] // 8 read as S
    [InlineData("Serial number: SN 9.NTZ-VS9A must", "SN 9NTZ-V89A", MatchKind.OcrTolerant)]
    [InlineData("Contract: CTR140/802 to applies", "CTR/40/802", MatchKind.OcrTolerant)]   // separator read as 1
    [InlineData("Invoice reference: [NV-2026-1756 be", "INV-2026-1756", MatchKind.OcrTolerant)] // I read as [
    [InlineData("Contract: CTR/40,t802 to applies", "CTR/40/802", MatchKind.OcrTolerant)]  // separator read as t
    [InlineData("Contract: CTRj94/115 within", "CTR/94/115", MatchKind.OcrTolerant)]       // separator read as j
    [InlineData("Contract: CTR/26f247 according", "CTR/26/247", MatchKind.OcrTolerant)]    // separator read as f
    [InlineData("Contract: CTR/86/()42 convenience", "CTR/86/042", MatchKind.OcrTolerant)] // zero read as () after /
    public void MatchesHowScannedIdsWereActuallyRead(string line, string query, MatchKind kind) => Assert.Equal(kind, Kind(line, query));

    [Theory]
    [InlineData("Ref INV-2026-0082", "INV-2026-0081")]   // a different document, one digit apart
    [InlineData("Ref INV-2026-00812", "INV-2026-0081")]  // longer ID containing the query
    [InlineData("Ref XINV-2026-0081", "INV-2026-0081")]
    [InlineData("PO-778806", "PO-778808")]
    [InlineData("Ref INV-2026-5555", "INV-2026-8555")]   // a printed 5 is never an 8; only the letter S may be
    [InlineData("Ref INV-2026-8555", "INV-2026-5585")]   // nor is a printed 8 a 5
    [InlineData("Contract: CTR/40/8O2X", "CTR/40/802")]
    [InlineData("Contract: CTR/40,t803", "CTR/40/802")]  // separator read as t, but a different last digit
    [InlineData("Contract: CTRx40/802", "CTR/40/802")]   // x is not a stroke a separator is read as
    [InlineData("Contract: CTRf36/247", "CTR/26/247")]   // separator as f plus a different digit: two differences
    [InlineData("Ref (a)()", "A00")]                     // "()" away from an ID is punctuation, not a zero
    public void NeverMatchesNearMissOrLongerIds(string line, string query) => Assert.Null(Kind(line, query));

    /// <summary>
    /// Not matched, recorded as gaps rather than tuned for: a separator read as a stroke when the query was typed without
    /// separators, U read as IJ (seen on the branch's seeds 17 and 19, not added), and zeros read as e.
    /// </summary>
    [Theory]
    [InlineData("Contract: CTR/40,t802 to applies", "CTR40802")]
    [InlineData("Serial number: SN HNIJ7-DHER according", "SN HNU7-DHER")]
    [InlineData("Ref po-469eee", "PO-469000")]
    public void KnownUnmatchedReadings(string line, string query) => Assert.Null(Kind(line, query));
}
