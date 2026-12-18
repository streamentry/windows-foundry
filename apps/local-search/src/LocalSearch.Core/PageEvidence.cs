using System.Globalization;
using System.Text;

namespace LocalSearch.Core;

/// <summary>A word as OCR read it, with its box in page pixels.</summary>
public sealed record OcrWord(string Text, double X, double Y, double Width, double Height);

public sealed record OcrLine(IReadOnlyList<OcrWord> Words);

/// <summary>OCR result of one page. Width/Height are the rendered page size the word boxes refer to.</summary>
public sealed record PageText(int Page, double Width, double Height, IReadOnlyList<OcrLine> Lines);

/// <summary>Box relative to the page (0–1), independent of the resolution the page was read at.</summary>
public readonly record struct PageBox(double Left, double Top, double Right, double Bottom)
{
    public bool Contains(double x, double y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Left:0.0000},{Top:0.0000},{Right:0.0000},{Bottom:0.0000}");
}

public enum MatchKind
{
    /// <summary>Same letters and digits as the query, ignoring case, spaces and punctuation.</summary>
    Exact,
    /// <summary>Matches only when characters OCR commonly confuses are treated as equal (O/0, I/l/1, S/5, B/8, Z/2, G/6).</summary>
    OcrTolerant,
}

public sealed record PageHit(string File, string Sha256, int Page, MatchKind Kind, string ReadAs, PageBox Box);

/// <summary>
/// Finds an identifier (serial number, invoice reference, clause number) in OCR word boxes. Matching ignores case,
/// spaces and punctuation, so "A81-3813", "a81 3813" and "A813813" are the same ID, but it must start and end at a
/// word or punctuation boundary, so "A81-3813" is not found inside "XA81-38135".
/// </summary>
public static class IdMatcher
{
    public const int MinimumLength = 3;

    public static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (char c in text.Normalize(NormalizationForm.FormKC))
            if (char.IsLetterOrDigit(c)) builder.Append(char.ToUpperInvariant(c));
        return builder.ToString();
    }

    /// <summary>Maps characters OCR commonly confuses to one representative.</summary>
    public static char Fold(char c) => c switch
    {
        'O' or 'Q' or 'D' => '0',
        'I' or 'L' or '|' => '1',
        'S' => '5',
        'B' => '8',
        'Z' => '2',
        'G' => '6',
        _ => c,
    };

    private readonly record struct Glyph(char Char, int Word, bool Boundary);

    public static IReadOnlyList<(MatchKind Kind, int FirstWord, int LastWord)> Find(OcrLine line, string query)
    {
        string wanted = Normalize(query);
        if (wanted.Length < MinimumLength) throw new ArgumentException($"Enter at least {MinimumLength} letters or digits.");
        string folded = new(wanted.Select(Fold).ToArray());

        var glyphs = new List<Glyph>();
        for (int w = 0; w < line.Words.Count; w++)
        {
            bool boundary = true;
            foreach (char raw in line.Words[w].Text.Normalize(NormalizationForm.FormKC))
            {
                if (!char.IsLetterOrDigit(raw)) { boundary = true; continue; }
                glyphs.Add(new(char.ToUpperInvariant(raw), w, boundary));
                boundary = false;
            }
        }

        var found = new List<(MatchKind, int, int)>();
        int coveredUntil = -1; // glyph index after the last match, so one printed ID yields one hit
        for (int start = 0; start < glyphs.Count; start++)
        {
            if (start < coveredUntil || !glyphs[start].Boundary) continue;
            int end = start + wanted.Length; // exclusive
            if (end <= glyphs.Count && (end == glyphs.Count || glyphs[end].Boundary))
            {
                bool exact = true, tolerant = true;
                for (int i = 0; i < wanted.Length && tolerant; i++)
                {
                    char c = glyphs[start + i].Char;
                    if (c != wanted[i]) exact = false;
                    if (Fold(c) != folded[i]) tolerant = false;
                }
                if (exact || tolerant)
                {
                    found.Add((exact ? MatchKind.Exact : MatchKind.OcrTolerant, glyphs[start].Word, glyphs[end - 1].Word));
                    coveredUntil = end;
                    continue;
                }
            }
            if (wanted.Length >= SlipMinimumLength && Slip(folded, 0, glyphs, start, 1) is int slipEnd and > 0)
            {
                found.Add((MatchKind.OcrTolerant, glyphs[start].Word, glyphs[slipEnd - 1].Word));
                coveredUntil = slipEnd;
            }
        }
        return found;
    }

    /// <summary>One OCR slip is tolerated only for identifiers of at least this many letters and digits.</summary>
    public const int SlipMinimumLength = 6;

    /// <summary>
    /// Known ways OCR splits one printed letter into several glyphs (after case folding and look-alike folding):
    /// K read as "IC" or "I&lt;", H as "I-I", M as "rn" or "IVI", W as "vv", D as "cl".
    /// </summary>
    private static readonly (char Printed, string Read)[] Splits =
        [('K', "1C"), ('K', "1"), ('H', "11"), ('M', "RN"), ('M', "1V1"), ('W', "VV"), ('0', "C1")];

    /// <summary>
    /// Matches the folded query against glyphs from <paramref name="at"/>, allowing at most <paramref name="budget"/>
    /// OCR slips: a letter split into glyphs (see <see cref="Splits"/>), a thin stroke (I, l, 1) missing, or an extra
    /// thin stroke. A digit or letter that OCR does not confuse never matches, so a different ID is not found.
    /// Returns the glyph index after the match, or -1.
    /// </summary>
    private static int Slip(string query, int qi, List<Glyph> glyphs, int at, int budget)
    {
        if (qi == query.Length) return at == glyphs.Count || glyphs[at].Boundary ? at : -1;
        if (at < glyphs.Count && Fold(glyphs[at].Char) == query[qi] && Slip(query, qi + 1, glyphs, at + 1, budget) is int same and >= 0) return same;
        if (budget == 0) return -1;
        if (query[qi] == '1' && Slip(query, qi + 1, glyphs, at, budget - 1) is int dropped and >= 0) return dropped;
        if (at < glyphs.Count && qi > 0 && Fold(glyphs[at].Char) == '1' && Slip(query, qi, glyphs, at + 1, budget - 1) is int extra and >= 0) return extra;
        foreach (var (printed, read) in Splits)
        {
            if (Fold(printed) != query[qi] || at + read.Length > glyphs.Count) continue;
            bool matches = true;
            for (int i = 0; i < read.Length && matches; i++) matches = Fold(glyphs[at + i].Char) == read[i];
            if (matches && Slip(query, qi + 1, glyphs, at + read.Length, budget - 1) is int split and >= 0) return split;
        }
        return -1;
    }

    public static IEnumerable<PageHit> Search(string file, string sha256, PageText page, string query)
    {
        foreach (var line in page.Lines)
            foreach (var (kind, first, last) in Find(line, query))
            {
                var words = line.Words.Skip(first).Take(last - first + 1).ToArray();
                double left = words.Min(w => w.X), top = words.Min(w => w.Y);
                double right = words.Max(w => w.X + w.Width), bottom = words.Max(w => w.Y + w.Height);
                yield return new(file, sha256, page.Page, kind,
                    string.Join(' ', words.Select(w => w.Text)),
                    new(left / page.Width, top / page.Height, right / page.Width, bottom / page.Height));
            }
    }
}

public enum PageState { Read, NoText, Failed }

public sealed record PageStatus(int Page, PageState State, string? Reason = null);

/// <summary>What was and was not searched in one file. A file with any page not Read is partly covered.</summary>
public sealed record FileCoverage(string File, string? Sha256, int? PageCount, IReadOnlyList<PageStatus> Pages, string? Skipped = null, bool FromCache = false)
{
    public int PagesRead => Pages.Count(p => p.State == PageState.Read);
    public bool Complete => Skipped is null && PageCount is { } n && Pages.Count == n && Pages.All(p => p.State != PageState.Failed);
}

public sealed record DocumentResult(FileCoverage Coverage, IReadOnlyList<PageText> Pages);

public static class EvidenceReport
{
    /// <summary>Exact matches first, then OCR-tolerant ones; within each, by file and page. Identical files are listed together.</summary>
    public static IReadOnlyList<PageHit> Rank(IEnumerable<PageHit> hits) =>
        [.. hits.OrderBy(h => h.Kind).ThenBy(h => h.Sha256, StringComparer.Ordinal).ThenBy(h => h.File, StringComparer.OrdinalIgnoreCase).ThenBy(h => h.Page).ThenBy(h => h.Box.Top)];

    public static string Summary(IReadOnlyList<FileCoverage> coverage)
    {
        int files = coverage.Count, skipped = coverage.Count(c => c.Skipped is not null);
        int pages = coverage.Sum(c => c.PageCount ?? 0), read = coverage.Sum(c => c.PagesRead);
        int blank = coverage.Sum(c => c.Pages.Count(p => p.State == PageState.NoText)), failed = coverage.Sum(c => c.Pages.Count(p => p.State == PageState.Failed));
        string text = string.Create(CultureInfo.CurrentCulture, $"{Count(files, "document")}, {Count(pages, "page")}: {read} read, {blank} with no recognisable text, {failed} failed; {Count(skipped, "document")} not searched.");
        return coverage.All(c => c.Complete) && blank == 0 ? text + " Every page was searched." : text + " Results cover only the pages read.";
    }

    private static string Count(int n, string noun) => string.Create(CultureInfo.CurrentCulture, $"{n} {noun}{(n == 1 ? "" : "s")}");

    /// <summary>Writes a citation CSV to a new file (never overwrites). Spreadsheet formulas are neutralised.</summary>
    public static void WriteCsv(string path, string query, IReadOnlyList<PageHit> hits, IReadOnlyList<FileCoverage> coverage)
    {
        var csv = new StringBuilder("query,match,file,page,sha256,box_left_top_right_bottom,read_as\r\n");
        foreach (var h in hits)
            csv.Append(Cell(query)).Append(',').Append(h.Kind == MatchKind.Exact ? "exact" : "ocr-tolerant").Append(',')
               .Append(Cell(h.File)).Append(',').Append(h.Page.ToString(CultureInfo.InvariantCulture)).Append(',').Append(h.Sha256).Append(',')
               .Append(Cell(h.Box.ToString())).Append(',').Append(Cell(h.ReadAs)).Append("\r\n");
        csv.Append(Cell("# coverage: " + Summary(coverage))).Append("\r\n");
        foreach (var c in coverage.Where(c => !c.Complete || c.Pages.Any(p => p.State != PageState.Read)))
        {
            string detail = c.Skipped ?? string.Join("; ", c.Pages.Where(p => p.State != PageState.Read).Select(p => $"page {p.Page}: {(p.State == PageState.NoText ? "no text recognised" : p.Reason)}"));
            csv.Append(Cell("# not fully searched: " + c.File + " — " + detail)).Append("\r\n");
        }
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(Encoding.UTF8.GetPreamble());
        stream.Write(Encoding.UTF8.GetBytes(csv.ToString()));
    }

    private static string Cell(string value)
    {
        string v = value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
        return v.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + v.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : v;
    }
}
