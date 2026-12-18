using LocalDictation.Core;
using Xunit;

namespace LocalDictation.Tests;

public sealed class GlossaryTests
{
    private static Glossary Make() => Glossary.Parse("""
        # technical terms
        kubectl = cube control
        PostgreSQL = Postgres Q L
        Sentry
        JSON = Jason
        Nguyễn Văn An = Nguyen Van An
        """);

    [Fact]
    public void MultiWordSpokenFormsAreAppliedAndDiacriticsRestored()
    {
        var r = Make().Apply("run cube control apply, then ask nguyen van an about postgres QL.");
        Assert.Equal("run kubectl apply, then ask Nguyễn Văn An about PostgreSQL.", r.Text);
        Assert.Equal(3, r.Applied.Count);
        Assert.Empty(r.Suggestions);
        Assert.Equal("kubectl", r.Text.Substring(r.Applied[0].Start, r.Applied[0].Length));
    }

    [Fact]
    public void SingleOrdinaryWordsAreOnlySuggested()
    {
        var r = Make().Apply("The sentry at the gate asked Jason for his badge.");
        Assert.Equal("The sentry at the gate asked Jason for his badge.", r.Text);
        Assert.Empty(r.Applied);
        var jason = Assert.Single(r.Suggestions, s => s.Term == "JSON");
        Assert.Equal("Jason", jason.Original);
        Assert.Equal("The sentry at the gate asked JSON for his badge.", Glossary.Accept(r.Text, jason));
    }

    [Fact]
    public void LearnedCorrectionIsSuggestedOnceThenAppliedAfterSecondConfirmation()
    {
        var g = Make();
        Assert.True(g.Learn("post gruss que EL", "PostgreSQL"));
        var first = g.Apply("we moved to post gruss que EL last month");
        Assert.Empty(first.Applied);
        var s = Assert.Single(first.Suggestions);
        Assert.Contains("once", s.Why);
        Assert.True(g.Learn(s.Original, s.Term)); // the user accepted it
        var second = g.Apply("the post gruss que EL replica is slow");
        Assert.Equal("the PostgreSQL replica is slow", second.Text);
    }

    [Theory]
    [InlineData("to")]
    [InlineData("law")]
    [InlineData("kubectl")]
    public void TooShortOrIdenticalFormsAreNotLearned(string heard) => Assert.False(Make().Learn(heard, "kubectl"));

    [Fact]
    public void AcceptRefusesStaleOffsets()
    {
        var r = Make().Apply("ask Jason");
        var s = Assert.Single(r.Suggestions);
        Assert.Throws<InvalidOperationException>(() => Glossary.Accept("ask Mason", s));
    }

    [Fact]
    public void KeysIgnoreCaseSpacingPunctuationAndDiacritics()
    {
        Assert.Equal("nguyenvanan", Glossary.Key("Nguyễn Văn An"));
        Assert.Equal("dangthithuy", Glossary.Key("Đặng Thị Thủy"));
        Assert.Equal("postgresql", Glossary.Key("Postgres-QL"));
        Assert.Equal(Glossary.Phonetic("Grafana"), Glossary.Phonetic("graff anna"));
    }

    [Fact]
    public void CorrectingASelectionReplacesItAndLearnsIt()
    {
        var g = Make();
        string text = "check the Grafana dashboard for post gruss que EL errors";
        int at = text.IndexOf("post gruss", StringComparison.Ordinal);
        string fixedText = g.Correct(text, at, "post gruss que EL".Length, "PostgreSQL");
        Assert.Equal("check the Grafana dashboard for PostgreSQL errors", fixedText);
        Assert.Contains("post gruss que EL", g.Entries.Single(e => e.Term == "PostgreSQL").Learned.Keys);
        Assert.Throws<ArgumentException>(() => g.Correct(text, 0, 5, "Grafana")); // not in the glossary
        Assert.Throws<ArgumentOutOfRangeException>(() => g.Correct(text, 4, 0, "JSON"));
    }

    [Fact]
    public void AfterEditDropsOverlapsAndMovesLaterSuggestions()
    {
        var r = Make().Apply("Jason said Jason again");
        Assert.Equal(2, r.Suggestions.Count);
        string text = Glossary.Accept(r.Text, r.Suggestions[0]);
        var rest = Glossary.AfterEdit(r.Suggestions.Skip(1), r.Suggestions[0].Start, r.Suggestions[0].Length, "JSON".Length);
        Assert.Equal("JSON said JSON again", Glossary.Accept(text, Assert.Single(rest)));
        Assert.Empty(Glossary.AfterEdit(rest, rest[0].Start + 1, 1, 3));
    }

    [Fact]
    public void PromptHintStaysWithinLimitAndKeepsWholeTerms()
    {
        var g = Make();
        Assert.Equal("kubectl, PostgreSQL, Sentry, JSON, Nguyễn Văn An", g.PromptHint());
        Assert.Equal("kubectl, PostgreSQL", g.PromptHint(20));
    }

    [Theory]
    [InlineData("kubectl = cube control\rJSON = Jason")]
    [InlineData("kubectl = cube control\r\nJSON = Jason")]
    [InlineData("kubectl = cube control\nJSON = Jason\n")]
    public void ParseAcceptsEveryLineEnding(string text) =>
        Assert.Equal(["kubectl", "JSON"], Glossary.Parse(text).Entries.Select(e => e.Term));

    [Fact]
    public void SavedGlossaryKeepsLearnedCorrectionsAndTheirCounts()
    {
        string dir = Directory.CreateTempSubdirectory("glossary-test-").FullName;
        try
        {
            var g = Make();
            g.Learn("Cuba Arnaz", "kubectl");
            g.Learn("post gruss que EL", "PostgreSQL");
            g.Learn("post gruss que EL", "PostgreSQL");
            string path = g.Save(Path.Combine(dir, "team.txt"));
            var loaded = Glossary.Load(path);
            Assert.Equal(g.Serialize(), loaded.Serialize());
            Assert.Equal("we use PostgreSQL", loaded.Apply("we use post gruss que EL").Text); // confirmed twice: automatic
            Assert.Empty(loaded.Apply("open Cuba Arnaz").Applied);                         // once: still a suggestion
            loaded.Learn("Cuba Arnaz", "kubectl");
            path = loaded.Save(path);                                                       // replaces its own file
            Assert.Equal(2, Glossary.Load(path).Entries.Single(e => e.Term == "kubectl").Learned["Cuba Arnaz"]);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void SaveNeverOverwritesOtherFilesAndNeedsTxt()
    {
        string dir = Directory.CreateTempSubdirectory("glossary-test-").FullName;
        try
        {
            string notes = Path.Combine(dir, "notes.txt");
            File.WriteAllText(notes, "my notes");
            Assert.Throws<IOException>(() => Make().Save(notes));
            Assert.Equal("my notes", File.ReadAllText(notes));
            Assert.Throws<ArgumentException>(() => Make().Save(Path.Combine(dir, "team.csv")));
            Assert.Throws<ArgumentException>(() => Make().Save("team.txt"));
            Assert.Single(Directory.GetFiles(dir)); // no temporary files left
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void KeepLearnedTakesTheHigherCountWithoutDoubling()
    {
        var a = Make(); a.Learn("Cuba Arnaz", "kubectl"); a.Learn("Cuba Arnaz", "kubectl");
        var b = Glossary.Parse(a.Serialize());
        b.KeepLearned(a);
        Assert.Equal(2, b.Entries.Single(e => e.Term == "kubectl").Learned["Cuba Arnaz"]);
        Assert.Throws<ArgumentException>(() => Glossary.Parse("kubectl <- x (confirmed 0)"));
    }

    [Fact]
    public void ParseRejectsLinesWithoutTerm() => Assert.Throws<ArgumentException>(() => Glossary.Parse("= cube control"));
}
