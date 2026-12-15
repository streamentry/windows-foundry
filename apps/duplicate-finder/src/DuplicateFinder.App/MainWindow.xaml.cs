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
            var result = await Task.Run(() => ImportAudit.Compare(incoming, archive, token.Token), token.Token);
            token.Token.ThrowIfCancellationRequested();
            // Files without an archive copy come first: that is the list a person acts on.
            var ordered = result.Rows.OrderBy(r => r.State == ImportAudit.Missing ? 0 : r.State == ImportAudit.Skipped ? 1 : 2);
            Output.Text = string.Join(Environment.NewLine, ordered.Select(r => $"{r.State} | {r.Incoming}{(r.Match is null ? "" : " -> " + r.Match)}").Concat(result.Errors));
            int missing = result.Rows.Count(r => r.State == ImportAudit.Missing);
            string scope = result.ArchiveScanned == 0
                ? "No photos or videos were found in the archive folder, so every incoming file shows as missing. Check the archive path."
                : $"{result.ArchiveScanned} archive files in {result.ArchiveFolders} folders ({result.ArchiveHashed} same-size files hashed).";
            Status.Text = $"{missing} of {result.Rows.Count} incoming files have no exact copy in the archive. {scope} {result.Errors.Count} skips/errors. Nothing changed.";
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
