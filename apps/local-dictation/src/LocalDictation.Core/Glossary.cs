using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LocalDictation.Core;

/// <summary>A glossary term as it must be written, the ways it is said, and forms learned from the user's corrections.</summary>
public sealed class GlossaryEntry(string term, IEnumerable<string> spoken)
{
    public string Term { get; } = term;
    public List<string> Spoken { get; } = spoken.Where(s => s.Length > 0).ToList();
    /// <summary>Recogniser output the user corrected to this term, with how many times they confirmed it.</summary>
    public Dictionary<string, int> Learned { get; } = new(StringComparer.Ordinal);
    internal IEnumerable<(string Form, bool Learned, int Confirmed)> Forms =>
        new[] { (Term, false, int.MaxValue) }.Concat(Spoken.Select(s => (s, false, int.MaxValue))).Concat(Learned.Select(l => (l.Key, true, l.Value)));
}

public sealed record Word(string Text, int Start)
{
    public int End => Start + Text.Length;
}

public enum ChangeKind { Applied, Suggested }

/// <summary>A replacement of <paramref name="Original"/> at <paramref name="Start"/> (in the text it refers to) by a glossary term.</summary>
public sealed record TermChange(int Start, int Length, string Original, string Term, ChangeKind Kind, string Why);

public sealed record GlossaryResult(string Text, IReadOnlyList<TermChange> Applied, IReadOnlyList<TermChange> Suggestions);

/// <summary>
/// Session glossary for dictated text. Only a span of two or more words that matches a term, a spoken form or a
/// learned correction exactly (ignoring case, spacing, punctuation and diacritics) is replaced automatically.
/// Single words and sound-alike spans are offered as suggestions, never applied silently, because a single word such
/// as "sentry" or "Jason" is often meant literally.
/// </summary>
public sealed partial class Glossary
{
    /// <summary>First line of a saved glossary; Save only overwrites files that start with it.</summary>
    public const string FileHeader = "# Bilingual Dictation glossary";

    [GeneratedRegex(@"^(?<term>[^=]+?)\s*<-\s*(?<heard>.+?)\s*\(confirmed\s+(?<n>\d{1,4})\)$", RegexOptions.CultureInvariant)]
    private static partial Regex LearnedLine();

    /// <summary>Plain text that <see cref="Parse"/> reads back, learned corrections included.</summary>
    public string Serialize()
    {
        var sb = new StringBuilder(FileHeader).Append("\r\n# One term per line: Term = how it is said; another way\r\n# Learned: Term <- what the recogniser wrote (confirmed N)\r\n");
        foreach (var e in entries)
            sb.Append(e.Term).Append(e.Spoken.Count > 0 ? " = " + string.Join("; ", e.Spoken) : "").Append("\r\n");
        foreach (var e in entries)
            foreach (var l in e.Learned)
                sb.Append(e.Term).Append(" <- ").Append(l.Key).Append(" (confirmed ").Append(l.Value.ToString(CultureInfo.InvariantCulture)).Append(")\r\n");
        return sb.ToString();
    }

    /// <summary>Adds what <paramref name="other"/> learned for terms this glossary has, keeping the higher confirmation count.</summary>
    public void KeepLearned(Glossary other)
    {
        foreach (var o in other.entries)
        {
            var mine = entries.FirstOrDefault(e => e.Term == o.Term);
            if (mine is null) continue;
            foreach (var l in o.Learned)
            {
                var same = mine.Learned.Keys.FirstOrDefault(k => Key(k) == Key(l.Key));
                if (same is null) mine.Learned[l.Key] = l.Value;
                else mine.Learned[same] = Math.Max(mine.Learned[same], l.Value);
            }
        }
    }

    public static Glossary Load(string path)
    {
        var info = new FileInfo(CheckPath(path));
        if (!info.Exists) throw new FileNotFoundException("No glossary file at " + info.FullName);
        if (info.Length > 1_000_000) throw new IOException("The glossary file is larger than 1 MB.");
        return Parse(File.ReadAllText(info.FullName, new UTF8Encoding(false, true)));
    }

    /// <summary>Writes the glossary to a .txt file through a temporary file. An existing file is replaced only if it is a saved glossary.</summary>
    public string Save(string path)
    {
        string full = CheckPath(path);
        if (File.Exists(full))
        {
            using var reader = new StreamReader(full, Encoding.UTF8);
            if (reader.ReadLine()?.TrimStart('\uFEFF') != FileHeader)
                throw new IOException("That file is not a saved glossary; choose another name so it is not overwritten.");
        }
        string temp = full + ".tmp-" + Guid.NewGuid().ToString("N")[..8];
        File.WriteAllText(temp, Serialize(), new UTF8Encoding(false));
        try { File.Move(temp, full, overwrite: true); }
        catch { File.Delete(temp); throw; }
        return full;
    }

    private static string CheckPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path.Trim()) || path.Trim().StartsWith(@"\\", StringComparison.Ordinal))
            throw new ArgumentException("Enter a full local path ending in .txt.");
        string full = Path.GetFullPath(path.Trim());
        if (!Path.GetExtension(full).Equals(".txt", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Glossary files end in .txt.");
        return full;
    }

    public const int MaxSpan = 4;
    /// <summary>Largest normalised phonetic distance (edit distance / longer key) for a suggestion. Chosen on the
    /// development voice: 0.15 had no wrong automatic change; 0.20 and above did once accepted suggestions were learned.</summary>
    public double SoundsLike { get; init; } = 0.15;
    public const int MinKey = 3;
    /// <summary>A learned correction is applied automatically only after the user confirmed it this often; until then it is a suggestion.
    /// Measured: one sloppy correction ("water will" for "Kubernetes module") otherwise rewrote later sentences.</summary>
    public const int AutoAfter = 2;

    private readonly List<GlossaryEntry> entries = [];
    public IReadOnlyList<GlossaryEntry> Entries => entries;

    /// <summary>One term per line: <c>Term = said as; also said as</c>. Lines starting with # are ignored.</summary>
    public static Glossary Parse(string text)
    {
        var glossary = new Glossary();
        foreach (string raw in text.Split(['\r', '\n'])) // a WinUI TextBox separates lines with \r alone
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (LearnedLine().Match(line) is { Success: true } learnedMatch)
            {
                string learnedTerm = learnedMatch.Groups["term"].Value.Trim(), heard = learnedMatch.Groups["heard"].Value.Trim();
                int times = int.Parse(learnedMatch.Groups["n"].Value, CultureInfo.InvariantCulture);
                if (learnedTerm.Length == 0 || learnedTerm.Length > 80 || heard.Length == 0 || times is < 1 or > 1000)
                    throw new ArgumentException($"Glossary line \"{line}\" is not a valid learned correction.");
                var owner = glossary.entries.FirstOrDefault(e => e.Term == learnedTerm) ?? glossary.Add(learnedTerm, []);
                string key = Key(heard);
                if (key.Length < 4 || key == Key(learnedTerm)) continue; // same rule as Learn
                var existingForm = owner.Learned.Keys.FirstOrDefault(k => Key(k) == key);
                owner.Learned[existingForm ?? heard] = Math.Max(times, existingForm is null ? 0 : owner.Learned[existingForm]);
                continue;
            }
            int eq = line.IndexOf('=');
            string term = (eq < 0 ? line : line[..eq]).Trim();
            if (term.Length == 0 || term.Length > 80) throw new ArgumentException($"Glossary line \"{line}\" needs a term before '='.");
            var spoken = eq < 0 ? [] : line[(eq + 1)..].Split(';').Select(s => s.Trim()).Where(s => s.Length > 0);
            glossary.Add(term, spoken);
        }
        return glossary;
    }

    public GlossaryEntry Add(string term, IEnumerable<string> spoken)
    {
        var existing = entries.FirstOrDefault(e => e.Term == term);
        if (existing is not null) { existing.Spoken.AddRange(spoken.Where(s => !existing.Spoken.Contains(s))); return existing; }
        var entry = new GlossaryEntry(term, spoken);
        entries.Add(entry);
        return entry;
    }

    /// <summary>Remember that the recogniser wrote <paramref name="heard"/> when <paramref name="term"/> was meant.</summary>
    public bool Learn(string heard, string term)
    {
        string key = Key(heard);
        if (key.Length < 4 || key == Key(term)) return false; // short words ("to", "law") are too common to learn
        var entry = entries.FirstOrDefault(e => e.Term == term) ?? Add(term, []);
        var known = entry.Learned.Keys.FirstOrDefault(k => Key(k) == key);
        if (known is not null) { entry.Learned[known]++; return true; }
        if (entry.Forms.Any(f => Key(f.Form) == key)) return false;
        entry.Learned[heard.Trim()] = 1;
        return true;
    }

    public static IReadOnlyList<Word> Words(string text)
    {
        var words = new List<Word>();
        int i = 0;
        while (i < text.Length)
        {
            while (i < text.Length && !IsWordChar(text[i])) i++;
            int start = i;
            while (i < text.Length && (IsWordChar(text[i]) || (text[i] is '\'' or '’' && i + 1 < text.Length && char.IsLetter(text[i + 1])))) i++;
            if (i > start) words.Add(new(text[start..i], start));
        }
        return words;
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;

    /// <summary>Lowercase letters and digits only, diacritics removed (đ→d), spacing and punctuation dropped.</summary>
    public static string Key(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (char c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            char lower = char.ToLowerInvariant(c);
            if (lower is 'đ') sb.Append('d');
            else if (char.IsLetterOrDigit(lower)) sb.Append(lower);
        }
        return sb.ToString();
    }

    /// <summary>Coarse English sound key: consonant skeleton with common voicing and spelling merges.</summary>
    public static string Phonetic(string text)
    {
        string s = Key(text);
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            char next = i + 1 < s.Length ? s[i + 1] : '\0';
            bool front = next is 'e' or 'i' or 'y';
            string? emit = c switch
            {
                'a' or 'e' or 'i' or 'o' or 'u' or 'y' => "a", // vowel groups kept as one marker
                'p' when next == 'h' => "f",
                's' when next == 'h' => "x",
                'c' when next == 'h' => "x",
                't' when next == 'h' => "0",
                'c' when next == 'k' => null,
                'c' => front ? "s" : "k",
                'g' when next == 'h' => null,
                'g' => front ? "j" : "k",
                'k' when i == 0 && next == 'n' => null,
                'w' when i == 0 && next == 'r' => null,
                'h' => null,
                'w' => next is 'a' or 'e' or 'i' or 'o' or 'u' ? "w" : null,
                'q' => "k",
                'x' => i == 0 ? "s" : "ks",
                'z' => "s",
                'v' => "f",
                'b' => "p",
                'd' => "t",
                _ => char.IsLetterOrDigit(c) ? c.ToString() : null,
            };
            if (emit is null) continue;
            foreach (char e in emit) if (sb.Length == 0 || sb[^1] != e) sb.Append(e);
        }
        return sb.ToString();
    }

    public static int Distance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) previous[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
    }

    private sealed record Candidate(int First, int Count, GlossaryEntry Entry, bool Exact, bool Learned, double Score, int Confirmed = int.MaxValue);

    public GlossaryResult Apply(string text)
    {
        var words = Words(text);
        var forms = entries.SelectMany(e => e.Forms.Select(f => (Entry: e, f.Form, f.Learned, f.Confirmed, Key: Key(f.Form), Sound: Phonetic(f.Form)))).Where(f => f.Key.Length > 0).ToArray();
        var applied = new List<TermChange>();
        var suggested = new List<TermChange>();
        var taken = new bool[words.Count];

        void Take(Candidate c)
        {
            for (int k = c.First; k < c.First + c.Count; k++) taken[k] = true;
            int start = words[c.First].Start, end = words[c.First + c.Count - 1].End;
            string original = text[start..end];
            if (original == c.Entry.Term || (c.Count == 1 && string.Equals(original, c.Entry.Term, StringComparison.OrdinalIgnoreCase)))
                return; // already written as the term (case aside)
            bool auto = c.Exact && c.Count >= 2 && c.Confirmed >= AutoAfter;
            string why = c.Exact
                ? (c.Learned ? (c.Confirmed >= AutoAfter ? "matches corrections you made earlier" : "matches a correction you made once; accept to apply it automatically next time") : "matches how the term is said")
                : string.Create(CultureInfo.InvariantCulture, $"sounds like {c.Entry.Term}");
            (auto ? applied : suggested).Add(new(start, end - start, original, c.Entry.Term, auto ? ChangeKind.Applied : ChangeKind.Suggested, why));
        }

        // Pass 1: exact matches anywhere in the text, longest first, so a sound-alike can never shadow one.
        for (int n = Math.Min(MaxSpan, words.Count); n >= 1; n--)
            for (int i = 0; i + n <= words.Count; i++)
            {
                if (Enumerable.Range(i, n).Any(k => taken[k])) continue;
                string spanKey = string.Concat(words.Skip(i).Take(n).Select(w => Key(w.Text)));
                foreach (var f in forms)
                    if (f.Key == spanKey) { Take(new(i, n, f.Entry, true, f.Learned, 0, f.Confirmed)); break; }
            }

        // Pass 2: sound-alikes of the glossary's own forms in the remaining words, best score first; suggestions only.
        var fuzzy = new List<Candidate>();
        for (int i = 0; i < words.Count; i++)
            for (int n = 1; n <= MaxSpan && i + n <= words.Count; n++)
            {
                if (Enumerable.Range(i, n).Any(k => taken[k])) break;
                string sound = Phonetic(string.Join(' ', words.Skip(i).Take(n).Select(w => w.Text)));
                if (sound.Length < MinKey) continue;
                foreach (var f in forms)
                {
                    if (f.Learned || f.Sound.Length < MinKey) continue; // sound-alikes only against what the user typed into the glossary
                    double score = (double)Distance(sound, f.Sound) / Math.Max(sound.Length, f.Sound.Length);
                    if (score <= SoundsLike) fuzzy.Add(new(i, n, f.Entry, false, false, score));
                }
            }
        foreach (var c in fuzzy.OrderBy(c => c.Score).ThenByDescending(c => c.Count).ThenBy(c => c.First))
            if (!Enumerable.Range(c.First, c.Count).Any(k => taken[k])) Take(c);

        // Build the corrected text and move suggestion offsets into it.
        var sb = new StringBuilder(text.Length);
        int at = 0, shift = 0;
        var moved = new List<TermChange>();
        var all = applied.Concat(suggested).OrderBy(c => c.Start).ToArray();
        var newApplied = new List<TermChange>();
        foreach (var c in all)
        {
            sb.Append(text, at, c.Start - at);
            int newStart = c.Start + shift;
            if (c.Kind == ChangeKind.Applied)
            {
                sb.Append(c.Term);
                shift += c.Term.Length - c.Length;
                newApplied.Add(c with { Start = newStart, Length = c.Term.Length });
            }
            else
            {
                sb.Append(text, c.Start, c.Length);
                moved.Add(c with { Start = newStart });
            }
            at = c.Start + c.Length;
        }
        sb.Append(text, at, text.Length - at);
        return new(sb.ToString(), newApplied, moved);
    }

    /// <summary>Accepts one suggestion in <paramref name="text"/> and returns the new text.</summary>
    public static string Accept(string text, TermChange suggestion)
    {
        if (suggestion.Start < 0 || suggestion.Start + suggestion.Length > text.Length || text.Substring(suggestion.Start, suggestion.Length) != suggestion.Original)
            throw new InvalidOperationException("The text changed; review the suggestions again.");
        return string.Concat(text.AsSpan(0, suggestion.Start), suggestion.Term, text.AsSpan(suggestion.Start + suggestion.Length));
    }

    /// <summary>Keeps the other suggestions usable after <paramref name="length"/> characters at <paramref name="start"/> became
    /// <paramref name="newLength"/> characters: overlapping ones are dropped, later ones move.</summary>
    public static IReadOnlyList<TermChange> AfterEdit(IEnumerable<TermChange> others, int start, int length, int newLength) =>
        others.Where(s => s.Start + s.Length <= start || s.Start >= start + length)
              .Select(s => s.Start >= start + length ? s with { Start = s.Start + newLength - length } : s)
              .ToArray();

    /// <summary>The user replaced the selected words with a term: returns the new text and remembers the correction
    /// (as a suggestion the first time, automatic after <see cref="AutoAfter"/> confirmations).</summary>
    public string Correct(string text, int start, int length, string term)
    {
        if (start < 0 || length <= 0 || start + length > text.Length) throw new ArgumentOutOfRangeException(nameof(start), "Select the misheard words first.");
        if (!entries.Any(e => e.Term == term)) throw new ArgumentException("Choose a term from the glossary.", nameof(term));
        string heard = text.Substring(start, length);
        Learn(heard, term);
        return string.Concat(text.AsSpan(0, start), term, text.AsSpan(start + length));
    }

    /// <summary>Terms for the recogniser's vocabulary hint, longest first, within <paramref name="max"/> characters.</summary>
    public string PromptHint(int max = 500)
    {
        var sb = new StringBuilder();
        foreach (string term in entries.Select(e => e.Term).Distinct())
        {
            if (term.Any(char.IsControl)) continue;
            int add = (sb.Length > 0 ? 2 : 0) + term.Length;
            if (sb.Length + add > max) break;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(term);
        }
        return sb.ToString();
    }
}
