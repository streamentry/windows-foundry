namespace LocalSearch.Core;

/// <summary>How a hit was matched, best first. Lower tiers are shown separately so a person can judge them.</summary>
public enum MatchKind
{
    /// <summary>The search text occurs as typed (ignoring case).</summary>
    Exact = 0,
    /// <summary>Same letters and digits, ignoring case, spaces and separators such as - / . _</summary>
    SameId = 1,
    /// <summary>Equal only after treating characters OCR commonly confuses as the same (O/Ø/()/0, I/L/1, S/5, B/8, Z/2).</summary>
    PossibleMisread = 2,
}

public readonly record struct IdMatch(MatchKind Kind, int Start, int Length);

/// <summary>
/// Finds an ID or phrase in one line of text. Matches must start and end on a token boundary, so
/// "INV-2026-0081" never matches inside "INV-2026-00812". Single-character edits (a different digit)
/// are deliberately not matched: near-miss IDs are usually different documents.
/// </summary>
public static class IdMatcher
{
    public const int MinFuzzyKey = 6;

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
        var (chars, positions) = Keyed(line, fold: false);
        if (Search(line, chars, positions, key) is { } same) return new(MatchKind.SameId, same.Start, same.Length);

        if (key.Length < MinFuzzyKey) return null;
        string folded = Key(query, fold: true);
        var (fchars, fpositions) = Keyed(line, fold: true);
        return Search(line, fchars, fpositions, folded) is { } misread ? new(MatchKind.PossibleMisread, misread.Start, misread.Length) : null;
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

    private static (string Chars, int[] Positions) Keyed(string line, bool fold)
    {
        var chars = new char[line.Length];
        var positions = new int[line.Length];
        int n = 0;
        for (int i = 0; i < line.Length; i++)
        {
            // Measured on scanned pages: a zero is sometimes read as "()". Count it as one character.
            if (fold && line[i] == '(' && i + 1 < line.Length && line[i + 1] == ')')
            {
                chars[n] = '0';
                positions[n++] = i++;
                continue;
            }
            if (!char.IsLetterOrDigit(line[i])) continue;
            char c = char.ToUpperInvariant(line[i]);
            chars[n] = fold ? Fold(c) : c;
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

    private static bool Bounded(string line, int start, int end) =>
        (start == 0 || !char.IsLetterOrDigit(line[start - 1]) || !char.IsLetterOrDigit(line[start])) &&
        (end >= line.Length || !char.IsLetterOrDigit(line[end]) || !char.IsLetterOrDigit(line[end - 1]));
}
