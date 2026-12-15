using DuplicateFinder.Core;
using Microsoft.UI.Xaml;

namespace DuplicateFinder.App;

public sealed partial class MainWindow : Window
{
    private CancellationTokenSource? operation;
    public MainWindow()
    {
        InitializeComponent();
        Closed += (_, _) => operation?.Cancel();
    }

    private void CancelClicked(object sender, RoutedEventArgs e) => operation?.Cancel();

    private async void RunClicked(object sender, RoutedEventArgs e)
    {
        if (operation is not null) return;
        using var token = new CancellationTokenSource();
        operation = token;
        Run.IsEnabled = false;
        Cancel.IsEnabled = true;
        Output.Text = "";
        Status.Text = "Working locally...";
        try
        {
            string incoming = Incoming.Text.Trim(), archive = Archive.Text.Trim();
            var result = await Task.Run(() => ImportAudit.Compare(incoming, archive, DuplicateFinder.Windows.PhotoReader.Signature, token.Token), token.Token);
            token.Token.ThrowIfCancellationRequested();
            // Files without an archive copy come first: that is the list a person acts on. Edited copies next: check them.
            var ordered = result.Rows.OrderBy(r => r.State switch { ImportAudit.Missing => 0, ImportAudit.Similar => 1, ImportAudit.Skipped => 2, _ => 3 });
            Output.Text = string.Join(Environment.NewLine, ordered.Select(r => $"{r.State} | {r.Incoming}{(r.Match is null ? "" : " -> " + r.Match)}{(r.Distance is double d ? $" (difference {d:0.00})" : "")}").Concat(result.Errors));
            int missing = result.Rows.Count(r => r.State == ImportAudit.Missing);
            int similar = result.Rows.Count(r => r.State == ImportAudit.Similar);
            string visual = similar == 0 ? "" : $" {similar} look like edited copies of archive photos (re-saved, resized, brightened or cropped); open both before deciding.";
            if (result.VisualSkipped > 0) visual += $" {result.VisualSkipped} photos could not be compared visually.";
            string scope = result.ArchiveScanned == 0
                ? "No photos or videos were found in the archive folder, so every incoming file shows as missing. Check the archive path."
                : $"{result.ArchiveScanned} archive files in {result.ArchiveFolders} folders ({result.ArchiveHashed} same-size files hashed).";
            Status.Text = $"{missing} of {result.Rows.Count} incoming files have no copy in the archive.{visual} {scope} {result.Errors.Count} skips/errors. Nothing changed.";
        }
        catch (OperationCanceledException) { Status.Text = "Cancelled. No result claimed."; }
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
