using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using LocalSearch.Core;
using LocalSearch.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace LocalSearch.App;

public sealed partial class MainWindow : Window
{
    /// <summary>One row in the results list; ToString is what the list and screen readers show.</summary>
    private sealed class Row(string text, PageHit? page = null, Evidence? line = null)
    {
        public PageHit? Page { get; } = page;
        public Evidence? Line { get; } = line;
        public override string ToString() => text;
    }

    private static readonly string CacheDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsFoundry", "LocalSearch", "ocr-cache");
    private CancellationTokenSource? operation;
    private string searchedFolder = "", searchedQuery = "";
    private IReadOnlyList<PageHit> pageHits = [];
    private IReadOnlyList<FileCoverage> coverage = [];
    private int renderRequest;

    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        Closed += (_, _) => operation?.Cancel();
        CsvPath.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "citations-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".csv");
        PageImage.SizeChanged += (_, _) => PlaceHighlight();
    }

    private void CancelClicked(object sender, RoutedEventArgs e) => operation?.Cancel();

    private async void RunClicked(object sender, RoutedEventArgs e)
    {
        if (operation is not null) return;
        using var token = new CancellationTokenSource();
        operation = token;
        Run.IsEnabled = false; Cancel.IsEnabled = true; Export.IsEnabled = false;
        Results.ItemsSource = null; CoverageText.Text = ""; ClearPage();
        string folder = Folder.Text.Trim(), query = Query.Text;
        bool subfolders = Subfolders.IsChecked == true;
        try
        {
            var rows = new List<Row>();
            string textSummary = "";
            // Text files: the existing exact line search (top folder only).
            if (!string.IsNullOrWhiteSpace(query))
            {
                var text = await Task.Run(() => EvidenceSearch.Find(folder, query, token.Token), token.Token);
                rows.AddRange(text.Hits.Select(h => new Row(string.Create(CultureInfo.CurrentCulture, $"Text · {h.File} · line {h.Line} · {h.Text}"), line: h)));
                textSummary = string.Create(CultureInfo.CurrentCulture, $"Text files: {text.Scanned} read, {text.Skipped.Count} skipped.");
            }

            if (IdMatcher.Normalize(query).Length < IdMatcher.MinimumLength)
            {
                Results.ItemsSource = rows;
                CoverageText.Text = textSummary + Environment.NewLine + $"Scanned documents were not searched: enter at least {IdMatcher.MinimumLength} letters or digits.";
                Status.Text = string.Create(CultureInfo.CurrentCulture, $"{rows.Count} text-file lines. Scanned documents need a longer search.");
                return;
            }
            var reader = new ScannedReader(new OcrCache(CacheDirectory));
            var progress = new Progress<string>(message => Status.Text = message + " (press Cancel to stop)");
            var result = await Task.Run(() => ScannedSearch.RunAsync(folder, subfolders, query, reader.ReadAsync, progress, token.Token), token.Token);
            token.Token.ThrowIfCancellationRequested();

            searchedFolder = folder; searchedQuery = query; pageHits = result.Hits; coverage = result.Coverage;
            rows.InsertRange(0, result.Hits.Select(h => new Row(string.Create(CultureInfo.CurrentCulture,
                $"{(h.Kind == MatchKind.Exact ? "Exact" : "OCR-tolerant")} · {h.File} · page {h.Page} · read as “{h.ReadAs}”"), page: h)));
            Results.ItemsSource = rows;

            var gaps = result.Coverage.Where(c => c.Skipped is not null || c.Pages.Any(p => p.State != PageState.Read))
                .Select(c => c.File + ": " + (c.Skipped ?? string.Join("; ", c.Pages.Where(p => p.State != PageState.Read)
                    .Select(p => $"page {p.Page} {(p.State == PageState.NoText ? "has no recognisable text" : "failed: " + p.Reason)}"))));
            CoverageText.Text = string.Join(Environment.NewLine, new[] { EvidenceReport.Summary(result.Coverage), textSummary }.Concat(gaps).Where(s => s.Length > 0));
            int exact = result.Hits.Count(h => h.Kind == MatchKind.Exact), tolerant = result.Hits.Count - exact;
            int cached = result.Coverage.Count(c => c.FromCache);
            Status.Text = string.Create(CultureInfo.CurrentCulture,
                $"{exact} exact and {tolerant} OCR-tolerant page matches; {rows.Count - result.Hits.Count} text-file lines. {cached} documents used saved page text.")
                + (result.Truncated ? " A file or match limit was reached, so results are incomplete." : "")
                + (tolerant > 0 ? " Check OCR-tolerant matches on the page image: they can also be a different identifier." : "");
            Export.IsEnabled = result.Hits.Count > 0 || result.Coverage.Count > 0;
            if (rows.Count > 0) Results.SelectedIndex = 0;
        }
        catch (OperationCanceledException) { Status.Text = "Cancelled. No result claimed."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
        { Status.Text = "Unable to complete: " + ex.Message; }
        finally
        {
            operation = null;
            Run.IsEnabled = true; Cancel.IsEnabled = false;
        }
    }

    private Row? Selected => Results.SelectedItem as Row;

    private async void ResultSelected(object sender, SelectionChangedEventArgs e)
    {
        ClearPage();
        if (Selected is not { } row) return;
        OpenDocument.IsEnabled = true;
        if (row.Line is { } line) { Evidence.Text = $"{line.File}, line {line.Line}"; return; }
        var hit = row.Page!;
        Evidence.Text = string.Create(CultureInfo.CurrentCulture, $"{hit.File}, page {hit.Page}. SHA-256 {hit.Sha256[..12]}…");
        int request = ++renderRequest;
        try
        {
            var (pixels, width, height) = await ScannedReader.RenderAsync(Path.Combine(searchedFolder, hit.File), hit.Page, CancellationToken.None);
            if (request != renderRequest) return;
            var bitmap = new WriteableBitmap(width, height);
            using (var stream = bitmap.PixelBuffer.AsStream()) stream.Write(pixels);
            bitmap.Invalidate();
            PageImage.Source = bitmap;
            PageImage.Width = Math.Min(width, Math.Max(400, PageScroller.ActualWidth - 24));
            PlaceHighlight();
            Highlight.Visibility = Visibility.Visible;
            // Bring the match into view.
            PageScroller.ChangeView(null, Math.Max(0, hit.Box.Top * PageImage.Width * height / width - 120), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            if (request == renderRequest) Status.Text = "The page could not be shown: " + ex.Message;
        }
    }

    private void PlaceHighlight()
    {
        if (Selected?.Page is not { } hit || PageImage.ActualWidth <= 0) return;
        double w = PageImage.ActualWidth, h = PageImage.ActualHeight, pad = 4;
        Canvas.SetLeft(Highlight, hit.Box.Left * w - pad);
        Canvas.SetTop(Highlight, hit.Box.Top * h - pad);
        Highlight.Width = (hit.Box.Right - hit.Box.Left) * w + 2 * pad;
        Highlight.Height = (hit.Box.Bottom - hit.Box.Top) * h + 2 * pad;
    }

    private void ClearPage()
    {
        PageImage.Source = null;
        Highlight.Visibility = Visibility.Collapsed;
        OpenDocument.IsEnabled = false;
        Evidence.Text = "Select a match to see its page.";
    }

    private void OpenClicked(object sender, RoutedEventArgs e)
    {
        string? file = Selected?.Page?.File ?? Selected?.Line?.File;
        if (file is null) return;
        string path = Path.Combine(searchedFolder, file);
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Status.Text = "Could not open the document: " + ex.Message; }
    }

    private void ExportClicked(object sender, RoutedEventArgs e)
    {
        string path = CsvPath.Text.Trim();
        if (!path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) || !Path.IsPathFullyQualified(path)) { Status.Text = "Enter a full path ending in .csv."; return; }
        try
        {
            EvidenceReport.WriteCsv(path, searchedQuery, pageHits, coverage);
            Status.Text = string.Create(CultureInfo.CurrentCulture, $"Saved {pageHits.Count} citation{(pageHits.Count == 1 ? "" : "s")} with page numbers, file hashes and coverage to {path}.");
        }
        catch (IOException) when (File.Exists(path)) { Status.Text = "A file with that name already exists; choose another name."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Status.Text = "Not saved: " + ex.Message; }
    }

    private void ClearCacheClicked(object sender, RoutedEventArgs e)
    {
        try { Status.Text = string.Create(CultureInfo.CurrentCulture, $"Removed saved page text for {new OcrCache(CacheDirectory).Clear()} documents. They will be read again next time."); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Status.Text = "Could not clear saved page text: " + ex.Message; }
    }
}
