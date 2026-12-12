using LocalAiWorkbench.Core;
using Microsoft.UI.Xaml;

namespace LocalAiWorkbench.App;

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
            string before = Before.Text, after = After.Text;
            var result = await Task.Run(() => EvidenceDiff.Compare(before, after, token.Token), token.Token);
            token.Token.ThrowIfCancellationRequested();
            Output.Text = string.Join(Environment.NewLine, result.Lines.Select(x => $"{x.Kind,-9} old {x.OldLine?.ToString() ?? "-"} / new {x.NewLine?.ToString() ?? "-"} | {x.Text}"));
            Status.Text = $"{result.Added} added lines; {result.Removed} removed lines. Exact text comparison, not a legal or semantic conclusion.";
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
