using System.Security.Cryptography;
using System.Text;
using LocalSearch.Core;
using LocalSearch.Windows;
using Microsoft.UI.Xaml;

namespace LocalSearch.App;

public sealed partial class MainWindow : Window
{
    private CancellationTokenSource? operation;
    public MainWindow()
    {
        InitializeComponent();
        Closed += (_, _) => operation?.Cancel();
    }

    private void CancelClicked(object sender, RoutedEventArgs e) => operation?.Cancel();

    /// <summary>Each folder's index is kept on this PC only, under the user's local application data.</summary>
    private static string StorePath(string root)
    {
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(root.ToUpperInvariant())))[..24];
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsFoundry", "DocumentFinder", "index-" + id + ".txt");
    }

    private static string Label(MatchKind kind) => kind switch
    {
        MatchKind.Exact => "Exact",
        MatchKind.SameId => "Same ID",
        MatchKind.PossibleMisread => "Possible OCR misread, check the page",
        _ => "Pieced together from damaged readings, check the page",
    };

    private async void RunClicked(object sender, RoutedEventArgs e)
    {
        if (operation is not null) return;
        using var token = new CancellationTokenSource();
        operation = token;
        Run.IsEnabled = false;
        Cancel.IsEnabled = true;
        Output.Text = "";
        Status.Text = "Working locally...";
        DocumentIndex? index = null;
        string? store = null;
        try
        {
            string folder = Folder.Text.Trim(), query = Query.Text.Trim();
            if (query.Length is 0 or > 256) throw new ArgumentException("Enter a search term of 1–256 characters.");
            var progress = new Progress<string>(p => Status.Text = p + " (read on this PC; Cancel keeps what has been read)");
            PageReader? scans = ScanReader.IsAvailable ? ScanReader.Read : null;
            var (coverage, result) = await Task.Run(() =>
            {
                index = DocumentIndex.For(folder);
                store = StorePath(index.Root);
                index = DocumentIndex.Load(index.Root, store);
                var c = index.Update(scans, progress, token.Token);
                index.Save(store);
                return (c, index.Search(query, token.Token));
            }, token.Token);

            var hits = result.Hits;
            Output.Text = string.Join(Environment.NewLine,
                hits.Select(h => $"{Label(h.Kind)} | {h.File} · page {h.Page} · line {h.Line} | {h.Text}")
                    .Concat(coverage.Failed.Select(f => "Not searchable: " + f))
                    .Concat(coverage.Skipped.Select(s => "Skipped: " + s)));
            int exact = hits.Count(h => h.Kind == MatchKind.Exact), same = hits.Count(h => h.Kind == MatchKind.SameId), misread = hits.Count(h => h.Kind == MatchKind.PossibleMisread), pieced = hits.Count(h => h.Kind == MatchKind.PageConsensus);
            string found = hits.Count == 0 ? "No matches." : $"{hits.Count} matches: {exact} exact, {same} same ID, {misread} possible OCR misreads{(pieced > 0 ? $", {pieced} pieced together from damaged readings" : "")}.";
            string ocr = scans is null ? " Windows OCR is not available, so PDFs and images were not read." : "";
            Status.Text = $"{found} Searched {coverage.Files} documents, {coverage.Pages} pages ({coverage.Read} read now, {coverage.Reused} unchanged); {coverage.Failed.Count} not searchable, {coverage.Skipped.Count} skipped.{ocr}"
                + (result.Truncated ? $" Only the first {DocumentIndex.MaxHits} matches are shown." : "") + " Nothing was changed.";
        }
        catch (OperationCanceledException)
        {
            // Keep the pages already read so the next search continues from here.
            if (index is not null && store is not null)
                try { index.Save(store); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            Status.Text = "Cancelled. Documents read so far are kept for the next search; no result is claimed.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
        { Status.Text = "Unable to complete: " + ex.Message; }
        finally
        {
            operation = null;
            Run.IsEnabled = true;
            Cancel.IsEnabled = false;
        }
    }
}
