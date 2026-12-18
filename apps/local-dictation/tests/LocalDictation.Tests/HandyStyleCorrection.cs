using System.Text;

namespace LocalDictation.Tests;

/// <summary>
/// Benchmark baseline only: a C# port of the custom-word correction in Handy v0.10.3 (MIT), as described from
/// src-tauri/src/audio_toolkit/text.rs at tag v0.10.3. Not Handy itself, and not shipped in the app.
/// Words, then for each position the 3-, 2- and 1-word group (larger first, ties keep the larger), compared with each
/// custom word by alphanumeric lowercase key: Levenshtein distance / longer length, times 0.3 when both are ASCII letters
/// with equal Soundex; accepted below the threshold (Handy default 0.18). Case pattern of the first original word and
/// outer punctuation are kept.
/// </summary>
public static class HandyStyleCorrection
{
    public const double DefaultThreshold = 0.18;

    public sealed record Change(string Original, string Term);

    public static (string Text, IReadOnlyList<Change> Changes) Apply(string text, IReadOnlyList<string> customWords, double threshold = DefaultThreshold)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var keys = customWords.Select(w => (Word: w, Key: Key(w))).Where(k => k.Key.Length > 0).ToArray();
        var output = new List<string>();
        var changes = new List<Change>();
        for (int i = 0; i < words.Length;)
        {
            (int N, string Word, double Score)? best = null;
            for (int n = 3; n >= 1; n--)
            {
                if (i + n > words.Length) continue;
                // A group may not run across punctuation that ends an earlier word.
                if (Enumerable.Range(i, n - 1).Any(k => TrailingPunctuation(words[k]).Length > 0)) continue;
                string candidate = string.Concat(words.Skip(i).Take(n).Select(Key));
                var match = BestMatch(candidate, keys, threshold);
                if (match is { } m && (best is null || m.Score < best.Value.Score)) best = (n, m.Word, m.Score);
            }
            if (best is { } b)
            {
                string first = words[i], last = words[i + b.N - 1];
                string original = string.Join(' ', words.Skip(i).Take(b.N));
                string replacement = LeadingPunctuation(first) + CasePattern(first, b.Word) + TrailingPunctuation(last);
                output.Add(replacement);
                if (original.Trim(Punct) != b.Word) changes.Add(new(original, b.Word));
                i += b.N;
            }
            else output.Add(words[i++]);
        }
        return (string.Join(' ', output), changes);
    }

    private static readonly char[] Punct = ".,;:!?\"'()[]".ToCharArray();

    private static (string Word, double Score)? BestMatch(string candidate, (string Word, string Key)[] keys, double threshold)
    {
        if (candidate.Length == 0 || candidate.Length > 50 || !candidate.All(c => c < 128 && char.IsLetterOrDigit(c))) return null;
        (string, double)? best = null;
        double bestScore = double.MaxValue;
        foreach (var (word, key) in keys)
        {
            int maxLen = Math.Max(candidate.Length, key.Length);
            if (Math.Abs(candidate.Length - key.Length) > Math.Max(maxLen * 0.25, 2.0)) continue;
            double score = (double)Levenshtein(candidate, key) / maxLen;
            if (candidate.All(char.IsAsciiLetter) && key.All(char.IsAsciiLetter) && Soundex(candidate) == Soundex(key)) score *= 0.3;
            if (score < threshold && score < bestScore) { bestScore = score; best = (word, score); }
        }
        return best;
    }

    public static string Key(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static string LeadingPunctuation(string w) => new(w.TakeWhile(c => !char.IsLetterOrDigit(c)).ToArray());

    private static string TrailingPunctuation(string w) => new(w.Reverse().TakeWhile(c => !char.IsLetterOrDigit(c)).Reverse().ToArray());

    private static string CasePattern(string original, string replacement)
    {
        string letters = new(original.Where(char.IsLetter).ToArray());
        if (letters.Length > 0 && letters.All(char.IsUpper)) return replacement.ToUpperInvariant();
        if (letters.Length > 0 && char.IsUpper(letters[0]) && replacement.Length > 0) return char.ToUpperInvariant(replacement[0]) + replacement[1..];
        return replacement;
    }

    private static int Levenshtein(string a, string b)
    {
        var prev = Enumerable.Range(0, b.Length + 1).ToArray();
        var cur = new int[b.Length + 1];
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }

    /// <summary>American Soundex (letter plus three digits; h and w do not separate equal codes).</summary>
    public static string Soundex(string word)
    {
        static char Code(char c) => char.ToLowerInvariant(c) switch
        {
            'b' or 'f' or 'p' or 'v' => '1',
            'c' or 'g' or 'j' or 'k' or 'q' or 's' or 'x' or 'z' => '2',
            'd' or 't' => '3',
            'l' => '4',
            'm' or 'n' => '5',
            'r' => '6',
            'h' or 'w' => 'h',
            _ => '0',
        };
        var sb = new StringBuilder().Append(char.ToUpperInvariant(word[0]));
        char last = Code(word[0]);
        foreach (char c in word.Skip(1))
        {
            char code = Code(c);
            if (code == 'h') continue;
            if (code != '0' && code != last) sb.Append(code);
            last = code;
            if (sb.Length == 4) break;
        }
        return sb.ToString().PadRight(4, '0');
    }
}
