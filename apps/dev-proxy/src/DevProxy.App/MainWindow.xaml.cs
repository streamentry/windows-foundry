using DevProxy.Core;
using Microsoft.UI.Xaml;

namespace DevProxy.App;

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
            var result = await Task.Run(() => ContractDiff.Compare(before, after, token.Token), token.Token);
            token.Token.ThrowIfCancellationRequested();
            Output.Text = result.Count == 0 ? "No differences under the supported comparison." : string.Join(Environment.NewLine, result.Select(x => $"{x.Path} | {x.Kind} | {x.BeforeType} -> {x.AfterType}"));
            Status.Text = $"{result.Count} differences. Positional array comparison; not a schema validation or compatibility guarantee." ;
        }
        catch (OperationCanceledException) { Status.Text = "Cancelled. No result claimed."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or System.Text.Json.JsonException)
        { Status.Text = "Unable to complete: " + ex.Message; }
        finally
        {
            operation = null;
            Run.IsEnabled = true;
            Cancel.IsEnabled = false;
        }
    }
}
