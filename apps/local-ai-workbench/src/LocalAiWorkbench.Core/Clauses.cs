using System.Text;
using System.Text.RegularExpressions;

namespace LocalAiWorkbench.Core;

/// <summary>A numbered clause (or paragraph) with the line where it starts.</summary>
public sealed record Clause(string Label, string Title, int Line, string Text, IReadOnlyList<string> Words, int Index);

/// <summary>One finding, citing the clause and line in each version. Material findings are what a reviewer must read.</summary>
public sealed record ClauseChange(string Kind, bool Material, Clause? Old, Clause? New, string Detail);

/// <summary>
/// Compares two versions clause by clause instead of line by line. Clauses are paired by their wording, not their number
/// or position, so renumbering, moving, re-wrapping, hyphenation, quote style, letter case and punctuation are reported
/// as non-material, while any changed word, number, obligation or negation is material and cited in both versions.
/// Deterministic; no model, so instructions inside a document are only text.
/// </summary>
public static partial class ClauseDiff
{
    private const int MaxChars = 400_000, MaxClauses = 2000;

    [GeneratedRegex(@"^\s*(?:(?:Section|Clause|Article|§)\s*(?<n>\d+(?:\.\d+)*[A-Za-z]?)[.:)]?|(?<n>\d+(?:\.\d+)*)[.)])\s+(?<rest>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Heading();
    [GeneratedRegex(@"[$€£]?\d[\d,.:/]*%?|\p{L}+(?:'\p{L}+)*")]
    private static partial Regex WordToken();
    [GeneratedRegex(@"^[$€£]?\d")]
    private static partial Regex NumberLike();

    private static readonly HashSet<string> Obligation = new(StringComparer.Ordinal) { "shall", "must", "may", "will", "should", "can", "agrees", "required", "optional", "entitled" };
    private static readonly HashSet<string> Negation = new(StringComparer.Ordinal) { "not", "no", "never", "without", "nor", "neither", "except", "unless" };

    private static string Normalize(string s) => s
        .Replace('‘', '\'').Replace('’', '\'').Replace('“', '"').Replace('”', '"')
        .Replace('–', '-').Replace('—', '-').Replace(' ', ' ');

    private static int Top(Match m) => int.TryParse(new string(m.Groups["n"].Value.TakeWhile(char.IsDigit).ToArray()), out int n) ? n : -1;

    /// <summary>
    /// A re-wrapped sentence can start a line with "Section 9 survives…". A heading starts with a capital letter (or is
    /// bare) and never goes back in numbering, so such lines stay part of their clause.
    /// </summary>
    private static bool IsHeading(Match m, int lastTop)
    {
        string rest = m.Groups["rest"].Value.TrimStart();
        if (rest.Length > 0 && char.IsLower(rest[0])) return false;
        int top = Top(m);
        return lastTop < 0 || top >= lastTop;
    }

    /// <summary>Splits text into clauses at numbered headings, or at blank lines when there are none.</summary>
    public static IReadOnlyList<Clause> Split(string text)
    {
        if (text.Length > MaxChars) throw new ArgumentException("Use at most 400,000 characters per version.");
        string[] lines = Normalize(text).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        bool numbered = lines.Any(l => Heading().IsMatch(l));
        var clauses = new List<Clause>();
        int lastTop = -1;
        var body = new StringBuilder(); string label = "Start"; string title = ""; int start = 1; int paragraph = 0;
        void Flush()
        {
            string joined = Regex.Replace(body.ToString(), @"(\p{L})-\n(\p{Ll})", "$1$2"); // re-join words hyphenated at a line break
            joined = Regex.Replace(joined, @"\s+", " ").Trim();
            if (joined.Length > 0 || label != "Start")
            {
                var words = WordToken().Matches(joined).Select(m => m.Value.ToLowerInvariant().TrimEnd('.', ',', ':')).Where(w => w.Length > 0).ToArray();
                if (words.Length > 0 || joined.Length > 0) clauses.Add(new(label, title, start, joined, words, clauses.Count));
                if (clauses.Count > MaxClauses) throw new ArgumentException($"Use at most {MaxClauses} clauses per version.");
            }
            body.Clear();
        }
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            var m = numbered ? Heading().Match(line) : Match.Empty;
            if (m.Success && !IsHeading(m, lastTop)) m = Match.Empty;
            if (m.Success)
            {
                Flush();
                label = "§" + m.Groups["n"].Value; start = i + 1; lastTop = Top(m);
                string rest = m.Groups["rest"].Value.Trim();
                title = rest.Length > 60 ? rest[..60] + "…" : rest;
                body.Append(rest).Append('\n');
            }
            else if (!numbered && line.Trim().Length == 0)
            {
                if (body.Length > 0) Flush();
            }
            else
            {
                if (!numbered && body.Length == 0) { label = "¶" + ++paragraph; start = i + 1; title = ""; }
                body.Append(line).Append('\n');
            }
        }
        Flush();
        for (int i = 0; i < clauses.Count; i++)
            if (clauses[i].Title.Length == 0 && clauses[i].Text.Length > 0)
                clauses[i] = clauses[i] with { Title = clauses[i].Text.Length > 60 ? clauses[i].Text[..60] + "…" : clauses[i].Text };
        return clauses;
    }

    private static double Similarity(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        if (a.Count == 0 && b.Count == 0) return 1;
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var w in a) counts[w] = counts.GetValueOrDefault(w) + 1;
        int common = 0;
        foreach (var w in b) if (counts.TryGetValue(w, out int c) && c > 0) { counts[w] = c - 1; common++; }
        return 2.0 * common / (a.Count + b.Count);
    }

    public static IReadOnlyList<ClauseChange> Compare(string before, string after, CancellationToken token = default)
    {
        var a = Split(before); var b = Split(after);
        var pairs = new List<(double Score, int I, int J)>();
        for (int i = 0; i < a.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            for (int j = 0; j < b.Count; j++)
            {
                double s = Similarity(a[i].Words, b[j].Words);
                if (s >= 0.5) pairs.Add((s + (a[i].Label == b[j].Label ? 0.001 : 0) - Math.Abs(i - j) * 1e-6, i, j));
            }
        }
        var usedA = new bool[a.Count]; var usedB = new bool[b.Count];
        var results = new List<ClauseChange>();
        var matched = new List<(Clause Old, Clause New)>();
        foreach (var p in pairs.OrderByDescending(p => p.Score))
        {
            if (usedA[p.I] || usedB[p.J]) continue;
            usedA[p.I] = usedB[p.J] = true;
            matched.Add((a[p.I], b[p.J]));
        }
        // "see Section 7" that became "see Section 8" only because clause 7 is now clause 8 is not a change.
        var renumbered = matched.Where(m => m.Old.Label.StartsWith('§') && m.New.Label.StartsWith('§'))
            .ToDictionary(m => m.Old.Label[1..].ToLowerInvariant(), m => m.New.Label[1..].ToLowerInvariant(), StringComparer.Ordinal);
        foreach (var (o, n) in matched) results.Add(Judge(o with { Words = MapReferences(o.Words, renumbered) }, n, o));
        for (int i = 0; i < a.Count; i++) if (!usedA[i]) results.Add(new("Removed", true, a[i], null, Quote(a[i].Text)));
        for (int j = 0; j < b.Count; j++) if (!usedB[j]) results.Add(new("Added", true, null, b[j], Quote(b[j].Text)));
        return results.OrderByDescending(r => r.Material).ThenBy(r => r.New?.Index ?? r.Old!.Index + 0.5).ToArray();
    }

    private static readonly HashSet<string> ReferenceWords = new(StringComparer.Ordinal) { "section", "sections", "clause", "clauses", "article", "articles", "paragraph" };

    private static string[] MapReferences(IReadOnlyList<string> words, IReadOnlyDictionary<string, string> renumbered) =>
        words.Select((w, k) => k > 0 && ReferenceWords.Contains(words[k - 1]) && renumbered.TryGetValue(w, out var to) ? to : w).ToArray();

    private static ClauseChange Judge(Clause o, Clause n, Clause original)
    {
        if (o.Words.SequenceEqual(n.Words))
        {
            bool moved = o.Label != n.Label || o.Index != n.Index;
            bool format = original.Text != n.Text;
            string kind = moved ? "Moved or renumbered, wording unchanged" : format ? "Case, punctuation or layout only" : "Unchanged";
            return new(kind, false, original, n, "");
        }
        // Word-level difference with a little context: which words left and which arrived.
        var (removed, added) = WordDiff(o.Words, n.Words);
        var reasons = new List<string>();
        var numbersOut = removed.Where(w => NumberLike().IsMatch(w)).ToArray(); var numbersIn = added.Where(w => NumberLike().IsMatch(w)).ToArray();
        if (numbersOut.Length + numbersIn.Length > 0) reasons.Add($"number changed: {Join(numbersOut)} → {Join(numbersIn)}");
        var obligationOut = removed.Where(Obligation.Contains).ToArray(); var obligationIn = added.Where(Obligation.Contains).ToArray();
        if (obligationOut.Length + obligationIn.Length > 0) reasons.Add($"obligation changed: {Join(obligationOut)} → {Join(obligationIn)}");
        if (removed.Concat(added).Any(Negation.Contains)) reasons.Add($"negation or exception changed: {Join(removed.Where(Negation.Contains))} → {Join(added.Where(Negation.Contains))}");
        var other = removed.Concat(added).Where(w => !NumberLike().IsMatch(w) && !Obligation.Contains(w) && !Negation.Contains(w)).ToArray();
        if (other.Length > 0 || reasons.Count == 0) reasons.Add($"wording changed: removed {Join(removed.Where(w => other.Contains(w)))}; added {Join(added.Where(w => other.Contains(w)))}");
        return new("Changed", true, original, n, string.Join("; ", reasons));
    }

    private static string Join(IEnumerable<string> words) { var list = words.Take(12).ToArray(); return list.Length == 0 ? "(none)" : "\"" + string.Join(" ", list) + "\""; }
    private static string Quote(string text) => "\"" + (text.Length > 140 ? text[..140] + "…" : text) + "\"";

    private static (List<string> Removed, List<string> Added) WordDiff(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        var dp = new int[a.Count + 1, b.Count + 1];
        for (int i = a.Count - 1; i >= 0; i--)
            for (int j = b.Count - 1; j >= 0; j--)
                dp[i, j] = a[i] == b[j] ? dp[i + 1, j + 1] + 1 : Math.Max(dp[i + 1, j], dp[i, j + 1]);
        var removed = new List<string>(); var added = new List<string>();
        int x = 0, y = 0;
        while (x < a.Count || y < b.Count)
        {
            if (x < a.Count && y < b.Count && a[x] == b[y]) { x++; y++; }
            else if (x < a.Count && (y == b.Count || dp[x + 1, y] >= dp[x, y + 1])) removed.Add(a[x++]);
            else added.Add(b[y++]);
        }
        return (removed, added);
    }

    public static string Report(IReadOnlyList<ClauseChange> changes)
    {
        int material = changes.Count(c => c.Material);
        var quiet = changes.Where(c => !c.Material && c.Kind != "Unchanged").ToArray();
        var sb = new StringBuilder($"Material changes: {material}. Non-material: {quiet.Length} (moved, renumbered, re-wrapped or formatting only). Unchanged: {changes.Count(c => c.Kind == "Unchanged")}.");
        foreach (var c in changes.Where(c => c.Material))
        {
            sb.Append("\n\n").Append(c.Kind.ToUpperInvariant()).Append(' ');
            if (c.Old is not null) sb.Append($"old {c.Old.Label} \"{c.Old.Title}\" (line {c.Old.Line})");
            if (c.Old is not null && c.New is not null) sb.Append(" → ");
            if (c.New is not null) sb.Append($"new {c.New.Label} \"{c.New.Title}\" (line {c.New.Line})");
            sb.Append("\n  ").Append(c.Detail);
        }
        if (quiet.Length > 0)
        {
            sb.Append("\n\nNon-material:");
            foreach (var c in quiet) sb.Append($"\n  {c.Old!.Label} → {c.New!.Label} \"{c.New.Title}\": {c.Kind}");
        }
        return sb.ToString();
    }
}
