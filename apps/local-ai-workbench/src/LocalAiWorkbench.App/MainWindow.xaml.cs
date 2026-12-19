using LocalAiWorkbench.Core;
using Microsoft.UI.Xaml;

namespace LocalAiWorkbench.App;

public sealed partial class MainWindow : Window
{
    private CancellationTokenSource? operation;
    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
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
            var result = await Task.Run(() => ClauseDiff.Compare(before, after, token.Token), token.Token);
            token.Token.ThrowIfCancellationRequested();
            Output.Text = ClauseDiff.Report(result).Replace("\n", Environment.NewLine, StringComparison.Ordinal);
            int material = result.Count(c => c.Material);
            Status.Text = $"{material} material changes, each cited in both versions. Clauses are paired by wording, so moved or renumbered clauses are not reported as changes. Not a legal conclusion.";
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
