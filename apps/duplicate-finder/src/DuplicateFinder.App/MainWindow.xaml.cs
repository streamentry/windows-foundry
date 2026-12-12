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
            Output.Text = string.Join(Environment.NewLine, result.Rows.Select(r => $"{r.State} | {r.Incoming}{(r.Match is null ? "" : " -> " + r.Match)}").Concat(result.Errors));
            Status.Text = $"{result.ArchiveHashed} archive files hashed; {result.Rows.Count} incoming files; {result.Errors.Count} skips/errors. Nothing changed.";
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
