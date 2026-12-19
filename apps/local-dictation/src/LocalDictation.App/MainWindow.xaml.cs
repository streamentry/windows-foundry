using LocalDictation.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LocalDictation.App;

public sealed partial class MainWindow : Window
{
    private sealed record SuggestionRow(TermChange Change)
    {
        public override string ToString() => $"“{Change.Original}” → {Change.Term} ({Change.Why})";
    }

    private CancellationTokenSource? operation;
    private Glossary glossary = new();
    private string? glossarySource;
    private string? beforeAuto;
    private string? lastSet; // TextChanged is raised asynchronously, so compare with the text this window set

    public MainWindow() { InitializeComponent(); Foundry.UsageStatistics.Bind(ShareUsageToggle); Closed += (_, _) => operation?.Cancel(); }

    private void CancelClicked(object sender, RoutedEventArgs e) => operation?.Cancel();

    /// <summary>Re-reads the glossary box, keeping corrections learned this session for terms that are still listed.</summary>
    private bool LoadGlossary()
    {
        if (GlossaryBox.Text == glossarySource) return true;
        Glossary parsed;
        try { parsed = Glossary.Parse(GlossaryBox.Text); }
        catch (ArgumentException ex) { Status.Text = ex.Message; return false; }
        parsed.KeepLearned(glossary); // the box may list learned corrections too; counts are not doubled
        glossary = parsed;
        glossarySource = GlossaryBox.Text;
        TermPicker.ItemsSource = glossary.Entries.Select(e => e.Term).ToList();
        return true;
    }

    private void GlossaryChanged(object sender, TextChangedEventArgs e) => Suggestions.Items.Clear();

    private static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";

    private void ShowGlossaryText()
    {
        GlossaryBox.Text = glossary.Serialize();
        glossarySource = GlossaryBox.Text;
    }

    private async void OpenGlossaryClicked(object sender, RoutedEventArgs e)
    {
        string path = GlossaryPath.Text;
        try
        {
            var loaded = await Task.Run(() => Glossary.Load(path));
            loaded.KeepLearned(glossary);
            glossary = loaded;
            ShowGlossaryText();
            TermPicker.ItemsSource = glossary.Entries.Select(x => x.Term).ToList();
            int learned = glossary.Entries.Sum(x => x.Learned.Count);
            Status.Text = $"Opened {Count(glossary.Entries.Count, "term")} and {Count(learned, "learned correction")}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Text.DecoderFallbackException)
        { Status.Text = ex is System.Text.DecoderFallbackException ? "The glossary file is not UTF-8 text." : ex.Message; }
    }

    private async void SaveGlossaryClicked(object sender, RoutedEventArgs e)
    {
        if (!LoadGlossary()) return;
        string path = GlossaryPath.Text;
        var toSave = glossary;
        try
        {
            string saved = await Task.Run(() => toSave.Save(path));
            ShowGlossaryText();
            Status.Text = $"Saved {Count(toSave.Entries.Count, "term")} and {Count(toSave.Entries.Sum(x => x.Learned.Count), "learned correction")} to {saved}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { Status.Text = ex.Message; }
    }

    private void OutputChanged(object sender, TextChangedEventArgs e)
    {
        if (Output.Text == lastSet) return;
        // The user edited the transcript: suggestion offsets are stale, and undo would discard their edit.
        if (Suggestions.Items.Count > 0) { Suggestions.Items.Clear(); Status.Text = "Transcript edited; choose Check terms to review terms again."; }
        beforeAuto = null; UndoAuto.IsEnabled = false;
    }

    private void SetOutput(string text)
    {
        lastSet = text;
        Output.Text = text;
    }

    private void ShowSuggestions(IEnumerable<TermChange> changes, int select)
    {
        Suggestions.Items.Clear();
        foreach (var s in changes) Suggestions.Items.Add(new SuggestionRow(s));
        if (Suggestions.Items.Count > 0) Suggestions.SelectedIndex = Math.Clamp(select, 0, Suggestions.Items.Count - 1);
    }

    private void ShowReview(string raw)
    {
        if (!LoadGlossary()) { SetOutput(raw); return; }
        if (glossary.Entries.Count == 0) { SetOutput(raw); Suggestions.Items.Clear(); Status.Text = "Add terms to the glossary to check names and identifiers."; return; }
        var result = glossary.Apply(raw);
        SetOutput(result.Text);
        beforeAuto = result.Applied.Count > 0 ? raw : null;
        UndoAuto.IsEnabled = beforeAuto is not null;
        ShowSuggestions(result.Suggestions, 0);
        string fixedPart = result.Applied.Count switch { 0 => "No terms fixed automatically", 1 => "1 term fixed automatically", int n => $"{n} terms fixed automatically" };
        string suggestPart = result.Suggestions.Count switch { 0 => "no suggestions", 1 => "1 suggestion to review", int n => $"{n} suggestions to review" };
        Status.Text = $"{fixedPart}; {suggestPart}. Review the transcript before use.";
    }

    private void CheckTermsClicked(object sender, RoutedEventArgs e) => ShowReview(Output.Text);

    private void UndoAutoClicked(object sender, RoutedEventArgs e)
    {
        if (beforeAuto is null) return;
        SetOutput(beforeAuto);
        beforeAuto = null; UndoAuto.IsEnabled = false; Suggestions.Items.Clear();
        Status.Text = "Automatic fixes undone; the transcript is as the engine returned it.";
    }

    private void Accept(SuggestionRow row)
    {
        string text;
        try { text = Glossary.Accept(Output.Text, row.Change); }
        catch (InvalidOperationException ex) { Status.Text = ex.Message; Suggestions.Items.Clear(); return; }
        int index = Suggestions.Items.IndexOf(row);
        var rest = Glossary.AfterEdit(Suggestions.Items.Cast<SuggestionRow>().Where(r => r != row).Select(r => r.Change), row.Change.Start, row.Change.Length, row.Change.Term.Length);
        glossary.Learn(row.Change.Original, row.Change.Term);
        SetOutput(text);
        beforeAuto = null; UndoAuto.IsEnabled = false; // undo would now discard the accepted change
        ShowSuggestions(rest, index);
        Status.Text = $"Replaced “{row.Change.Original}” with {row.Change.Term}. {Suggestions.Items.Count} left to review.";
    }

    private void AcceptClicked(object sender, RoutedEventArgs e)
    {
        if (Suggestions.SelectedItem is SuggestionRow row) Accept(row);
        else Status.Text = "Select a suggestion to accept.";
    }

    private void SuggestionDoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e) => AcceptClicked(sender, e);

    private void DismissClicked(object sender, RoutedEventArgs e)
    {
        if (Suggestions.SelectedItem is not SuggestionRow row) { Status.Text = "Select a suggestion to dismiss."; return; }
        int index = Suggestions.SelectedIndex;
        Suggestions.Items.Remove(row);
        if (Suggestions.Items.Count > 0) Suggestions.SelectedIndex = Math.Min(index, Suggestions.Items.Count - 1);
        Status.Text = $"Kept “{row.Change.Original}”. {Suggestions.Items.Count} left to review.";
    }

    private void CorrectClicked(object sender, RoutedEventArgs e)
    {
        if (!LoadGlossary()) return;
        if (TermPicker.SelectedItem is not string term) { Status.Text = "Choose the term to write."; return; }
        int start = Output.SelectionStart, length = Output.SelectionLength;
        if (length == 0) { Status.Text = "Select the misheard words in the transcript first."; return; }
        string heard = Output.SelectedText;
        string text = glossary.Correct(Output.Text, start, length, term);
        var rest = Glossary.AfterEdit(Suggestions.Items.Cast<SuggestionRow>().Select(r => r.Change), start, length, term.Length);
        SetOutput(text);
        beforeAuto = null; UndoAuto.IsEnabled = false;
        ShowSuggestions(rest, 0);
        Status.Text = $"Replaced “{heard}” with {term}. It will be suggested next time; after a second confirmation it is fixed automatically.";
    }

    private async void RunClicked(object sender, RoutedEventArgs e)
    {
        if (operation is not null) return;
        if (Trusted.IsChecked != true) { Status.Text = "Confirm that you trust the chosen local engine and model."; return; }
        if (!LoadGlossary()) return;
        using var token = new CancellationTokenSource(); operation = token;
        Run.IsEnabled = false; Cancel.IsEnabled = true; SetOutput(""); Suggestions.Items.Clear(); beforeAuto = null; UndoAuto.IsEnabled = false;
        Status.Text = "Running selected local engine...";
        try
        {
            string hint = Prompt.Text.Trim().Length > 0 ? Prompt.Text.Trim() : glossary.PromptHint();
            var options = new TranscriptionOptions(Engine.Text.Trim(), Model.Text.Trim(), Audio.Text.Trim(), Language.SelectedIndex switch { 1 => "en", 2 => "vi", _ => "auto" }, hint);
            var result = await Task.Run(() => Transcription.Run(options, token.Token), token.Token);
            token.Token.ThrowIfCancellationRequested();
            if (result.Text.Length == 0) { Status.Text = "No transcript returned." + (result.CleanupWarning is null ? "" : " " + result.CleanupWarning); return; }
            ShowReview(result.Text);
            if (result.CleanupWarning is not null) Status.Text += " " + result.CleanupWarning;
        }
        catch (OperationCanceledException) { Status.Text = "Cancelled or timed out. No result claimed."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        { Status.Text = ex.Message; }
        finally { operation = null; Run.IsEnabled = true; Cancel.IsEnabled = false; }
    }
}
