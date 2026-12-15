namespace LocalSearch.Core;

/// <summary>How a hit was matched, best first. Lower tiers are shown separately so a person can judge them.</summary>
public enum MatchKind
{
    /// <summary>The search text occurs as typed (ignoring case).</summary>
    Exact = 0,
    /// <summary>Same letters and digits, ignoring case, spaces and separators such as - / . _</summary>
    SameId = 1,
    /// <summary>
    /// Equal only after allowing characters OCR commonly confuses (O/Ø/()/0, I/L/[/|/1, Z/2, B/8, and S read
    /// for 5 or 8) and a separator read as a thin stroke (CTR/40/802 read as CTR140/802 or CTR/40,t802).
    /// </summary>
    PossibleMisread = 2,
    /// <summary>
    /// No single reading on the page matches, but at least two readings on the same page are each one
    /// character off, at different places, so together they spell the ID. A near-miss ID (a different
    /// document) differs at the same place in every reading and is never reported this way.
    /// </summary>
    PageConsensus = 3,
}

public readonly record struct IdMatch(MatchKind Kind, int Start, int Length);

/// <summary>A reading that differs from the searched ID in exactly one character, at <see cref="Offset"/>.</summary>
public readonly record struct NearReading(int Start, int Length, int Offset);

/// <summary>
/// Finds an ID or phrase in one line of text. Matches must start and end on a token boundary, so
/// "INV-2026-0081" never matches inside "INV-2026-00812". A single different character is never a match
/// on its own: near-miss IDs are usually different documents (see <see cref="MatchKind.PageConsensus"/>).
/// </summary>
public static class IdMatcher
{
    public const int MinFuzzyKey = 6;
    /// <summary>Shortest ID (letters and digits) for which one-off readings may be combined on a page.</summary>
    public const int MinConsensusKey = 8;

    private const char FiveOrEight = '§';

    public static IdMatch? Find(string line, string query)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(query);
        query = query.Trim();
        if (query.Length == 0) return null;

        for (int at = line.IndexOf(query, StringComparison.OrdinalIgnoreCase); at >= 0; at = line.IndexOf(query, at + 1, StringComparison.OrdinalIgnoreCase))
            if (Bounded(line, at, at + query.Length)) return new(MatchKind.Exact, at, query.Length);

        string key = Key(query, fold: false);
        if (key.Length == 0) return null;
        var (chars, positions) = Keyed(line);
        if (Search(line, chars, positions, key) is { } same) return new(MatchKind.SameId, same.Start, same.Length);

        if (key.Length < MinFuzzyKey) return null;
        return Align(line, query, budget: 0) is { } misread ? new(MatchKind.PossibleMisread, misread.Start, misread.Length) : null;
    }

    /// <summary>A reading on this line that is exactly one character off the ID (after OCR folding), or null.</summary>
    public static NearReading? FindNear(string line, string query)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(query);
        query = query.Trim();
        if (Key(query, fold: false).Length < MinConsensusKey) return null;
        return Align(line, query, budget: 1) is { Offset: >= 0 } near ? near : null;
    }

    /// <summary>The comparable form of an ID: upper-case letters and digits only.</summary>
    public static string Key(string text, bool fold = false)
    {
        var chars = new char[text.Length];
        int n = 0;
        foreach (char c in text)
            if (char.IsLetterOrDigit(c)) chars[n++] = fold ? Fold(char.ToUpperInvariant(c)) : char.ToUpperInvariant(c);
        return new string(chars, 0, n);
    }

    private static char Fold(char c) => c switch
    {
        'O' or 'Q' or 'Ø' => '0',
        'I' or 'L' => '1',
        'S' => '5',
        'B' => '8',
        'Z' => '2',
        _ => c,
    };

    private static (string Chars, int[] Positions) Keyed(string line)
    {
        var chars = new char[line.Length];
        var positions = new int[line.Length];
        int n = 0;
        for (int i = 0; i < line.Length; i++)
        {
            if (!char.IsLetterOrDigit(line[i])) continue;
            chars[n] = char.ToUpperInvariant(line[i]);
            positions[n++] = i;
        }
        return (new string(chars, 0, n), positions[..n]);
    }

    private static (int Start, int Length)? Search(string line, string chars, int[] positions, string key)
    {
        for (int at = chars.IndexOf(key, StringComparison.Ordinal); at >= 0; at = chars.IndexOf(key, at + 1, StringComparison.Ordinal))
        {
            int start = positions[at], end = positions[at + key.Length - 1] + 1;
            if (Bounded(line, start, end)) return (start, end - start);
        }
        return null;
    }

    // ---- OCR-tolerant alignment -------------------------------------------------------------------

    private readonly record struct Glyph(char C, int Pos, bool Thin);

    /// <summary>The line as folded glyphs. Measured on scanned pages: "()" is a zero, "[" or "|" an I, S stands for 5 or 8.</summary>
    private static Glyph[] Glyphs(string line)
    {
        var glyphs = new List<Glyph>(line.Length);
        for (int i = 0; i < line.Length; i++)
        {
            char raw = line[i];
            if (raw == '(' && i + 1 < line.Length && line[i + 1] == ')') { glyphs.Add(new('0', i++, false)); continue; }
            // A separator misread as a stroke: a stray lowercase t/f/j/l/i anywhere, or a 1/I/L/|/[ that has no
            // real separator before it ("CTR140/802"). A 1 after a real separator is a digit ("CTR/40/1802").
            bool joined = i > 0 && char.IsLetterOrDigit(line[i - 1]);
            if (raw is '[' or '|') { glyphs.Add(new('1', i, joined)); continue; }
            if (!char.IsLetterOrDigit(raw)) continue;
            char up = char.ToUpperInvariant(raw);
            char c = up == 'S' ? FiveOrEight : Fold(up);
            glyphs.Add(new(c, i, raw is 't' or 'f' or 'j' or 'l' or 'i' || (c == '1' && joined)));
        }
        return glyphs.ToArray();
    }

    private static bool Same(char wanted, char seen) => wanted == seen || (seen == FiveOrEight && wanted is '5' or '8');

    /// <summary>
    /// Aligns the folded query with the line. Where the query has a separator, one thin glyph on the line may
    /// stand for it. Up to <paramref name="budget"/> substitutions are allowed; Offset is the substituted query
    /// position, or -1 when none was needed.
    /// </summary>
    private static NearReading? Align(string line, string query, int budget)
    {
        var want = new List<char>(query.Length);
        var separatorBefore = new List<bool>(query.Length);
        bool pendingSeparator = false;
        foreach (char raw in query)
        {
            if (!char.IsLetterOrDigit(raw)) { pendingSeparator = want.Count > 0; continue; }
            want.Add(Fold(char.ToUpperInvariant(raw)));
            separatorBefore.Add(pendingSeparator);
            pendingSeparator = false;
        }
        if (want.Count == 0) return null;
        var glyphs = Glyphs(line);
        NearReading? best = null;
        for (int start = 0; start < glyphs.Length; start++)
        {
            if (Walk(glyphs, start, want, separatorBefore, 0, budget, -1) is not { } found) continue;
            int from = glyphs[start].Pos, to = glyphs[found.End].Pos + 1;
            if (!Bounded(line, from, to)) continue;
            var reading = new NearReading(from, to - from, found.Offset);
            if (found.Offset < 0) return reading; // a reading with no substitution beats any other
            best ??= reading;
        }
        return best;
    }

    private static (int End, int Offset)? Walk(Glyph[] g, int j, List<char> want, List<bool> separatorBefore, int i, int budget, int offset)
    {
        if (j >= g.Length) return null;
        // A thin stroke where the query has a separator ("CTR140/802", "CTR/40,t802") may be skipped.
        if (i > 0 && separatorBefore[i] && g[j].Thin && j + 1 < g.Length && Walk(g, j + 1, want, separatorBefore, i, budget, offset) is { } skipped)
            return skipped;
        bool same = Same(want[i], g[j].C);
        if (!same && budget == 0) return null;
        int nextOffset = same ? offset : i, nextBudget = same ? budget : budget - 1;
        if (i == want.Count - 1) return (j, nextOffset);
        return Walk(g, j + 1, want, separatorBefore, i + 1, nextBudget, nextOffset);
    }

    private static bool Bounded(string line, int start, int end) =>
        (start == 0 || !char.IsLetterOrDigit(line[start - 1]) || !char.IsLetterOrDigit(line[start])) &&
        (end >= line.Length || !char.IsLetterOrDigit(line[end]) || !char.IsLetterOrDigit(line[end - 1]));
}
