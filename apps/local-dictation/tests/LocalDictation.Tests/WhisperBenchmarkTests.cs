using System.Globalization;
using LocalDictation.Core;
using Xunit;
using Xunit.Abstractions;

namespace LocalDictation.Tests;

/// <summary>
/// The glossary benchmark on whisper.cpp output: Fixtures/whisper-corpus.tsv was produced by make-whisper-corpus.ps1 from
/// the same 240 sentences and TTS voices as asr-corpus.tsv, transcribed by whisper-cli (ggml-small) with the app's own
/// arguments, once without a prompt and once with the glossary prompt hint. Three conditions are scored with the same
/// simulated user as <see cref="GlossaryBenchmarkTests"/>: whisper alone (the engine with no vocabulary help), whisper with
/// the glossary prompt, and the app (prompt plus glossary fixes and suggestions). Synthetic English speech only.
/// </summary>
public sealed class WhisperBenchmarkTests(ITestOutputHelper log)
{
    private static GlossaryBenchmarkTests.Utterance[] Load(string file, string voice, bool prompted) =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", file))
            .Where(l => !l.StartsWith('#') && l.Length > 0)
            .Select(l => l.Split('\t'))
            .Where(p => p[0] == voice)
            .Select(p => new GlossaryBenchmarkTests.Utterance(p[0], p[1], p[2], p[3].Length == 0 ? [] : p[3].Split('|'), prompted ? p[5] : p[4]))
            .ToArray();

    [Theory]
    [InlineData("whisper-corpus.tsv", "Zira", 120)]   // development: the glossary and the prompt fix were made on this set
    [InlineData("whisper-corpus.tsv", "David", 120)]  // development
    [InlineData("heldout-whisper.tsv", "Zira", 85)]   // held out: new sentences written after the development set was scored
    [InlineData("heldout-whisper.tsv", "David", 85)]  // held out
    public void AppCutsTerminologyRetypingOnWhisperOutput(string file, string voice, int sentences)
    {
        var plain = Load(file, voice, prompted: false);
        var prompted = Load(file, voice, prompted: true);
        Assert.Equal(sentences, plain.Length);
        voice = $"{voice} ({file})";
        var alone = GlossaryBenchmarkTests.Run(plain);
        var promptOnly = GlossaryBenchmarkTests.Run(prompted);
        var app = GlossaryBenchmarkTests.Run(prompted, log.WriteLine);
        log.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{voice}: {alone.Occurrences} term occurrences. Whisper alone: {alone.RawErrors} terms to retype. " +
            $"Whisper with glossary prompt: {promptOnly.RawErrors} wrong. App: {app.AfterAuto} wrong after automatic fixes, " +
            $"{app.Accepted} one-action accepts, {app.Typed} retyped; wrong automatic changes {app.WrongAuto}; unrelated suggestions {app.Noise}; " +
            $"control sentences: {app.ControlAuto} automatic changes, {app.ControlSuggestions} suggestions."));
        Assert.Equal(0, app.WrongAuto);
        Assert.Equal(0, app.ControlAuto);
        Assert.True(app.Noise <= plain.Length / 2, "at most one unrelated suggestion per two sentences");
        Assert.True(app.Typed <= alone.RawErrors, "the app never leaves more to retype than whisper alone");

        // Handy-style baseline (port of Handy v0.10.3's custom-word correction, default threshold) on whisper with no
        // prompt, same 25 terms, no spoken forms. Handy offers no suggestions: every remaining error is retyped and every
        // wrong replacement has to be undone by hand.
        var custom = Glossary.Parse(GlossaryBenchmarkTests.GlossaryText).Entries.Select(e => e.Term).ToArray();
        int left = 0, wrong = 0, controlWrong = 0;
        foreach (var u in plain)
        {
            var (fixedText, changes) = HandyStyleCorrection.Apply(u.Heard, custom);
            foreach (string term in u.Terms.Distinct()) left += Math.Max(0, u.Terms.Count(t => t == term) - GlossaryBenchmarkTests.Count(fixedText, term));
            var bad = changes.Where(c => !u.Terms.Contains(c.Term)).ToArray();
            wrong += bad.Length;
            if (u.Terms.Length == 0) controlWrong += bad.Length;
            foreach (var c in bad) log.WriteLine($"{u.Id} HANDY-STYLE WRONG \"{c.Original}\" -> {c.Term}");
        }
        log.WriteLine($"{voice}: Handy-style custom words on whisper alone: {left} terms still to retype, {wrong} wrong replacements to undo ({controlWrong} on control sentences); manual fixes {left + wrong}. App manual fixes {app.Typed} retyped + {app.Accepted} one-action accepts.");
    }

    [Fact]
    public void HandyStylePortMatchesItsRule()
    {
        Assert.Equal("R163", HandyStyleCorrection.Soundex("Robert"));
        Assert.Equal("A261", HandyStyleCorrection.Soundex("Ashcraft"));
        Assert.Equal("Ask Jira.", HandyStyleCorrection.Apply("Ask jiro.", ["Jira"]).Text);                       // 1/4, Soundex J600 both: 0.25 * 0.3
        Assert.Equal("J500", HandyStyleCorrection.Soundex("json"));
        Assert.Equal("Please check Jason.", HandyStyleCorrection.Apply("Please check Jason.", ["JSON"]).Text);     // 1/5 = 0.2, Soundex J250 differs
        Assert.Equal("Send it to Grafana now.", HandyStyleCorrection.Apply("Send it to graffana now.", ["Grafana"]).Text); // 1/8 < 0.18
        Assert.Equal("I think super bass is slow.", HandyStyleCorrection.Apply("I think super bass is slow.", ["Supabase"]).Text);
        Assert.Empty(HandyStyleCorrection.Apply("Grafana is up.", ["Grafana"]).Changes);
    }
}
