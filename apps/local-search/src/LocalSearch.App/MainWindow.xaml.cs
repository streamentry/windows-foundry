using LocalSearch.Core;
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
            string folder = Folder.Text.Trim(), query = Query.Text;
            var result = await Task.Run(() => EvidenceSearch.Find(folder, query, token.Token), token.Token);
            token.Token.ThrowIfCancellationRequested();
            Output.Text = string.Join(Environment.NewLine, result.Hits.Select(h => $"{h.File}:{h.Line} | {h.Text}").Concat(result.Skipped.Select(s => "Skipped: " + s)));
            Status.Text = $"{result.Scanned} files scanned; {result.Hits.Count} matches shown; {result.Skipped.Count} skipped." + (result.Truncated ? " Scope or result limit reached." : "");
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
