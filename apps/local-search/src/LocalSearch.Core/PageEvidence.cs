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

    /// <summary>Maps characters OCR commonly confuses to one representative. Ø is a zero as Windows OCR reads it on scans.</summary>
    public static char Fold(char c) => c switch
    {
        'O' or 'Q' or 'D' or 'Ø' => '0',
        'I' or 'L' or '|' => '1',
        'S' => '5',
        'B' => '8',
        'Z' => '2',
        'G' => '6',
        _ => c,
    };

    /// <summary>
    /// True when a glyph read on the page may stand for the folded query character. Besides <see cref="Fold"/>, the
    /// letter S may stand for 8 as well as 5 (measured: "INV-2026-S555" for INV-2026-8555). A printed digit 5 never
    /// stands for 8, so INV-2026-5555 is not INV-2026-8555.
    /// </summary>
    private static bool Same(char glyph, char folded) => Fold(glyph) == folded || (glyph == 'S' && folded == '8');

    /// <param name="Thin">A lowercase t, f, j, l or i, or a 1/I/l joined to the glyph before it: what a separator
    /// such as "/" can be read as ("CTR/40/802" read as "CTRj40/802" or "CTR140/802").</param>
    private readonly record struct Glyph(char Char, int Word, bool Boundary, bool Thin);

    private static List<Glyph> Glyphs(OcrLine line)
    {
        var glyphs = new List<Glyph>();
        for (int w = 0; w < line.Words.Count; w++)
        {
            bool boundary = true;
            string text = line.Words[w].Text.Normalize(NormalizationForm.FormKC);
            for (int i = 0; i < text.Length; i++)
            {
                char raw = text[i];
                // Measured: a zero read as "()" inside an ID ("PO-7788()8", "CTR/86/()42"), so it must touch a letter or digit.
                if (raw == '(' && i + 1 < text.Length && text[i + 1] == ')' &&
                    ((i > 0 && char.IsLetterOrDigit(text[i - 1])) || (i + 2 < text.Length && char.IsLetterOrDigit(text[i + 2]))))
                { glyphs.Add(new('Ø', w, boundary, false)); boundary = false; i++; continue; }
                if (!char.IsLetterOrDigit(raw)) { boundary = true; continue; }
                char upper = char.ToUpperInvariant(raw);
                glyphs.Add(new(upper, w, boundary, raw is 't' or 'f' or 'j' or 'l' or 'i' || (!boundary && Fold(upper) == '1')));
                boundary = false;
            }
        }
        return glyphs;
    }

    public static IReadOnlyList<(MatchKind Kind, int FirstWord, int LastWord)> Find(OcrLine line, string query)
    {
        string wanted = Normalize(query);
        if (wanted.Length < MinimumLength) throw new ArgumentException($"Enter at least {MinimumLength} letters or digits.");
        string folded = new(wanted.Select(Fold).ToArray());
        var separatorBefore = SeparatorsBefore(query);

        var glyphs = Glyphs(line);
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
                    if (!Same(c, folded[i])) tolerant = false;
                }
                if (exact || tolerant)
                {
                    found.Add((exact ? MatchKind.Exact : MatchKind.OcrTolerant, glyphs[start].Word, glyphs[end - 1].Word));
                    coveredUntil = end;
                    continue;
                }
            }
            if (wanted.Length >= SlipMinimumLength && Slip(folded, separatorBefore, 0, glyphs, start, 1, true) is int slipEnd and > 0)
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
    /// thin stroke. Where the query has a separator, one thin glyph (see <see cref="Glyph"/>) may stand for it at no
    /// cost. A digit or letter that OCR does not confuse never matches, so a different ID is not found.
    /// Returns the glyph index after the match, or -1.
    /// </summary>
    private static int Slip(string query, bool[] separatorBefore, int qi, List<Glyph> glyphs, int at, int budget, bool maySkip)
    {
        if (qi == query.Length) return at == glyphs.Count || glyphs[at].Boundary ? at : -1;
        if (maySkip && separatorBefore[qi] && at + 1 < glyphs.Count && glyphs[at].Thin && Slip(query, separatorBefore, qi, glyphs, at + 1, budget, false) is int separator and >= 0) return separator;
        if (at < glyphs.Count && Same(glyphs[at].Char, query[qi]) && Slip(query, separatorBefore, qi + 1, glyphs, at + 1, budget, true) is int same and >= 0) return same;
        if (budget == 0) return -1;
        if (query[qi] == '1' && Slip(query, separatorBefore, qi + 1, glyphs, at, budget - 1, true) is int dropped and >= 0) return dropped;
        if (at < glyphs.Count && qi > 0 && Fold(glyphs[at].Char) == '1' && Slip(query, separatorBefore, qi, glyphs, at + 1, budget - 1, maySkip) is int extra and >= 0) return extra;
        foreach (var (printed, read) in Splits)
        {
            if (Fold(printed) != query[qi] || at + read.Length > glyphs.Count) continue;
            bool matches = true;
            for (int i = 0; i < read.Length && matches; i++) matches = Fold(glyphs[at + i].Char) == read[i];
            if (matches && Slip(query, separatorBefore, qi + 1, glyphs, at + read.Length, budget - 1, true) is int split and >= 0) return split;
        }
        return -1;
    }

    /// <summary>For each letter or digit of the query: whether a separator (space, -, / …) comes right before it.</summary>
    private static bool[] SeparatorsBefore(string query)
    {
        var result = new List<bool>();
        bool pending = false;
        foreach (char c in query.Normalize(NormalizationForm.FormKC))
        {
            if (!char.IsLetterOrDigit(c)) { pending = result.Count > 0; continue; }
            result.Add(pending);
            pending = false;
        }
        return [.. result];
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
