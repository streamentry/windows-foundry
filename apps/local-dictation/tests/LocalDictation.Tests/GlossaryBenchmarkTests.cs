using System.Globalization;
using LocalDictation.Core;
using Xunit;
using Xunit.Abstractions;

namespace LocalDictation.Tests;

/// <summary>
/// Benchmark on real recogniser output: Fixtures/asr-corpus.tsv was produced by make-asr-corpus.ps1 (Windows desktop TTS
/// voices recognised by the offline Windows desktop dictation recogniser). 100 utterances with 25 glossary terms
/// (technical names and Vietnamese personal names) plus 20 control sentences per voice. Zira is the development voice;
/// David is held out. A simulated user works through each voice's session in order: accepts a correct suggestion with
/// one action, otherwise retypes the term (which the glossary learns). English audio only.
/// </summary>
public sealed class GlossaryBenchmarkTests(ITestOutputHelper log)
{
    public const string GlossaryText = """
        kubectl = cube control
        PostgreSQL = Postgres Q L
        Grafana
        Terraform
        Redis
        nginx = engine X
        OAuth = O auth
        JSON = Jason
        GraphQL = graph Q L
        pytest = pie test
        Kafka
        Kubernetes
        DynamoDB = Dynamo D B
        Jira
        Sentry
        Nguyễn Văn An = Nguyen Van An
        Trần Thị Mai = Tran Thi Mai
        Vercel
        Supabase = Supa base
        Elasticsearch = Elastic search
        Prometheus
        gRPC = G R P C
        TypeScript
        Dockerfile = Docker file
        Phạm Quốc Bảo = Pham Quoc Bao
        """;

    public sealed record Utterance(string Voice, string Id, string Reference, string[] Terms, string Heard);

    public static IReadOnlyList<Utterance> Corpus() =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "asr-corpus.tsv"))
            .Where(l => !l.StartsWith('#') && l.Length > 0)
            .Select(l => l.Split('\t'))
            .Select(p => new Utterance(p[0], p[1], p[2], p[3].Length == 0 ? [] : p[3].Split('|'), p[4]))
            .ToArray();

    /// <summary>Whole-word presence of the term, ignoring case, keeping diacritics.</summary>
    public static int Count(string text, string term)
    {
        int n = 0;
        for (int at = text.IndexOf(term, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(term, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            bool left = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
            bool right = at + term.Length == text.Length || !char.IsLetterOrDigit(text[at + term.Length]);
            if (left && right) n++;
        }
        return n;
    }

    /// <summary>The words of <paramref name="heard"/> aligned to the reference words of <paramref name="term"/> (word-level edit alignment).</summary>
    public static (int Start, int Length)? AlignedSpan(string reference, string heard, string term, IReadOnlyList<string> said)
    {
        var refWords = Glossary.Words(reference).Select(w => Glossary.Key(w.Text)).ToArray();
        var termWords = Glossary.Words(term).Select(w => Glossary.Key(w.Text)).ToArray();
        int first = -1;
        for (int i = 0; i + termWords.Length <= refWords.Length && first < 0; i++)
            if (refWords.Skip(i).Take(termWords.Length).SequenceEqual(termWords)) first = i;
        if (first < 0) return null;
        var hypWords = Glossary.Words(heard);
        var hyp = hypWords.Select(w => Glossary.Key(w.Text)).ToArray();
        int n = refWords.Length, m = hyp.Length;
        var d = new int[n + 1, m + 1];
        for (int i = 0; i <= n; i++) d[i, 0] = i;
        for (int j = 0; j <= m; j++) d[0, j] = j;
        for (int i = 1; i <= n; i++)
            for (int j = 1; j <= m; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (refWords[i - 1] == hyp[j - 1] ? 0 : 1));
        // Backtrace: hypothesis words matched/substituted to the term's reference words, and insertions inside the span.
        var owner = new int[m]; Array.Fill(owner, -1);
        var inserted = new bool[m];
        int a = n, b = m;
        while (a > 0 || b > 0)
        {
            if (a > 0 && b > 0 && d[a, b] == d[a - 1, b - 1] + (refWords[a - 1] == hyp[b - 1] ? 0 : 1)) { owner[b - 1] = a - 1; a--; b--; }
            else if (b > 0 && d[a, b] == d[a, b - 1] + 1) { owner[b - 1] = a > 0 ? a - 1 : 0; inserted[b - 1] = true; b--; }
            else a--;
        }
        int last = first + termWords.Length - 1;
        var mine = Enumerable.Range(0, m).Where(j => owner[j] >= first && owner[j] <= last).ToArray();
        if (mine.Length == 0) return null;
        // The user selects all the misheard words: extend over neighbouring words that match no reference word exactly
        // when that brings the selection closer to how the term sounds.
        // Only words the recogniser inserted can join; a word standing in for another reference word ("will" for "module") cannot.
        bool Free(int j) => j >= 0 && j < m && (inserted[j] || (owner[j] >= first && owner[j] <= last));
        var sounds = said.Append(term).Select(Glossary.Phonetic).ToArray();
        double Fit(int lo, int hi)
        {
            string p = Glossary.Phonetic(string.Join(' ', hypWords.Skip(lo).Take(hi - lo + 1).Select(w => w.Text)));
            return sounds.Min(x => (double)Glossary.Distance(p, x) / Math.Max(1, Math.Max(p.Length, x.Length)));
        }
        int bestLo = mine.Min(), bestHi = mine.Max();
        double best = Fit(bestLo, bestHi);
        for (int lo = mine.Min(); lo >= Math.Max(0, mine.Min() - 2) && (lo == mine.Min() || Free(lo)); lo--)
            for (int hi = mine.Max(); hi <= Math.Min(m - 1, mine.Max() + 2) && (hi == mine.Max() || Free(hi)); hi++)
                if (Fit(lo, hi) < best - 1e-9) { best = Fit(lo, hi); bestLo = lo; bestHi = hi; }
        int s = hypWords[bestLo].Start, e = hypWords[bestHi].End;
        return (s, e - s);
    }

    public sealed record Score(int Occurrences, int RawErrors, int AfterAuto, int Accepted, int Typed, int WrongAuto, int Noise, int ControlAuto, int ControlSuggestions);

    public static Score Run(IEnumerable<Utterance> session, Action<string>? trace = null, double? soundsLike = null)
    {
        var parsed = Glossary.Parse(GlossaryText);
        var glossary = soundsLike is { } threshold ? new Glossary { SoundsLike = threshold } : new Glossary();
        foreach (var entry in parsed.Entries) glossary.Add(entry.Term, entry.Spoken);
        int occurrences = 0, raw = 0, afterAuto = 0, accepted = 0, typed = 0, wrongAuto = 0, noise = 0, controlAuto = 0, controlSuggestions = 0;
        foreach (var u in session)
        {
            var result = glossary.Apply(u.Heard);
            string text = result.Text;
            wrongAuto += result.Applied.Count(c => !u.Terms.Contains(c.Term));
            foreach (var c in result.Applied.Where(c => !u.Terms.Contains(c.Term))) trace?.Invoke($"{u.Id} WRONG AUTO \"{c.Original}\" -> {c.Term} in \"{u.Heard}\"");
            noise += result.Suggestions.Count(s => !u.Terms.Contains(s.Term));
            foreach (var s in result.Suggestions.Where(s => !u.Terms.Contains(s.Term))) trace?.Invoke($"{u.Id} NOISE \"{s.Original}\" -> {s.Term} ({s.Why})");
            if (u.Terms.Length == 0) { controlAuto += result.Applied.Count; controlSuggestions += result.Suggestions.Count; }
            var suggestions = result.Suggestions.ToList();
            foreach (string term in u.Terms.Distinct())
            {
                int want = u.Terms.Count(t => t == term);
                occurrences += want;
                raw += Math.Max(0, want - Count(u.Heard, term));
                int missing = Math.Max(0, want - Count(text, term));
                afterAuto += missing;
                for (int k = 0; k < missing; k++)
                {
                    // The user accepts a suggestion only where the term was actually said (it overlaps the aligned words).
                    var where = AlignedSpan(u.Reference, text, term, glossary.Entries.First(e => e.Term == term).Spoken);
                    var take = where is { } w ? suggestions.FirstOrDefault(s => s.Term == term && s.Start < w.Start + w.Length && w.Start < s.Start + s.Length) : null;
                    if (take is not null)
                    {
                        int delta = take.Term.Length - take.Length;
                        text = Glossary.Accept(text, take);
                        glossary.Learn(take.Original, term); // an accepted suggestion is a confirmed correction too
                        suggestions.Remove(take);
                        suggestions = suggestions.Select(s => s.Start > take.Start ? s with { Start = s.Start + delta } : s).ToList();
                        accepted++;
                        continue;
                    }
                    typed++;
                    var span = AlignedSpan(u.Reference, text, term, glossary.Entries.First(e => e.Term == term).Spoken);
                    if (span is { } sp)
                    {
                        string heard = text.Substring(sp.Start, sp.Length);
                        bool learned = glossary.Learn(heard, term);
                        trace?.Invoke($"{u.Id} typed {term} over \"{heard}\"{(learned ? " (learned)" : "")}");
                        text = string.Concat(text.AsSpan(0, sp.Start), term, text.AsSpan(sp.Start + sp.Length));
                        suggestions = suggestions.Where(s => s.Start + s.Length <= sp.Start || s.Start >= sp.Start + sp.Length)
                            .Select(s => s.Start > sp.Start ? s with { Start = s.Start + term.Length - sp.Length } : s).ToList();
                    }
                    else trace?.Invoke($"{u.Id} typed {term} (no aligned span in \"{text}\")");
                }
            }
        }
        return new(occurrences, raw, afterAuto, accepted, typed, wrongAuto, noise, controlAuto, controlSuggestions);
    }

    private void Report(string voice, Score s)
    {
        log.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{voice}: {s.Occurrences} term occurrences; raw errors {s.RawErrors}; after automatic fixes {s.AfterAuto} ({1 - (double)s.AfterAuto / s.RawErrors:P0} fewer); " +
            $"one-action accepts {s.Accepted}; retyped {s.Typed} ({1 - (double)s.Typed / s.RawErrors:P0} fewer than retyping every error); " +
            $"wrong automatic changes {s.WrongAuto}; unrelated suggestions {s.Noise}; automatic changes on control sentences {s.ControlAuto}; suggestions on control sentences {s.ControlSuggestions}"));
    }

    [Theory]
    [InlineData("Zira")]   // development
    [InlineData("David")]  // held out
    public void GlossaryCutsTerminologyFixesOnRealRecognizerOutput(string voice)
    {
        var session = Corpus().Where(u => u.Voice == voice).ToArray();
        Assert.Equal(120, session.Length);
        var score = Run(session, log.WriteLine);
        Report(voice, score);
        Assert.Equal(0, score.WrongAuto);
        Assert.Equal(0, score.ControlAuto);
        Assert.True(score.Noise <= session.Length / 2, "at most one unrelated suggestion per two sentences");
        // Brief 10 gate: >=20% fewer terminology errors OR 30% less correction time. Time is not measured; the proxy is
        // the share of errors the user must retype (the rest are fixed automatically or accepted with one action).
        // Measured: the development voice meets both; the held-out voice meets only the correction proxy (about 6% fewer
        // errors before any action, because its misrecognitions vary more between occurrences).
        Assert.True(score.AfterAuto <= 0.8 * score.RawErrors || score.Typed <= 0.7 * score.RawErrors,
            $"neither >=20% fewer errors ({score.AfterAuto}/{score.RawErrors}) nor >=30% fewer retyped corrections ({score.Typed}/{score.RawErrors})");
    }
}
