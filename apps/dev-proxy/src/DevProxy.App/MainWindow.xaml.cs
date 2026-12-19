using DevProxy.Core;
using Microsoft.UI.Xaml;

namespace DevProxy.App;

public sealed partial class MainWindow : Window
{
    private CancellationTokenSource? operation;
    private HarResponse? imported;
    private readonly HashSet<string> removed = new(StringComparer.Ordinal);

    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        Closed += (_, _) => operation?.Cancel();
    }

    private void CancelClicked(object sender, RoutedEventArgs e) => operation?.Cancel();

    private async void ImportClicked(object sender, RoutedEventArgs e)
    {
        string path = HarPath.Text.Trim().Trim('"');
        ImportHar.IsEnabled = false;
        try
        {
            if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal) || !File.Exists(path))
                throw new ArgumentException("Enter the full path of a local HAR file.");
            if (new FileInfo(path).Length > Har.MaxBytes) throw new ArgumentException("The HAR file is larger than 50 MB.");
            var excluded = new HashSet<string>(StringComparer.Ordinal);
            var (response, body) = await Task.Run(() =>
            {
                string har = File.ReadAllText(path);
                var responses = Har.JsonResponses(har);
                if (responses.Count == 0) throw new ArgumentException("The HAR file has no JSON responses with content.");
                Har.CollectExcluded(har, excluded);
                return (responses[0], Sanitizer.Json(responses[0].Body, excluded));
            });
            removed.Clear(); removed.UnionWith(excluded);
            imported = response;
            Before.Text = body; // edits after import are sanitized again on export
            ExportCapsule.IsEnabled = true;
            ImportInfo.Text = $"{response.Method} {Sanitizer.Url(response.Url, new HashSet<string>())} → {response.Status}. Headers and cookies were not imported; {removed.Count} sensitive values were removed.";
            Status.Text = "Imported the first JSON response with secrets removed. Paste a new response to check the contract.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException)
        { Status.Text = "Unable to import: " + ex.Message; }
        finally { ImportHar.IsEnabled = true; }
    }

    private void ExportClicked(object sender, RoutedEventArgs e)
    {
        if (imported is null) return;
        try
        {
            string folder = ExportFolder.Text.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(folder) || folder.StartsWith(@"\\", StringComparison.Ordinal) || !Directory.Exists(folder))
                throw new ArgumentException("Enter the full path of an existing local folder.");
            var all = new HashSet<string>(removed, StringComparer.Ordinal);
            string body = Sanitizer.Json(Before.Text, all); // anything pasted or edited since import is sanitized again
            string text = CapsuleFile.Build(imported, body, all, out int leaks);
            if (leaks > 0) throw new InvalidOperationException($"{leaks} sensitive values would still be in the capsule; nothing was saved.");
            string file = Path.Combine(folder, "capsule-" + Guid.NewGuid().ToString("N")[..8] + ".json");
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream)) writer.Write(text);
            int after = Sanitizer.Leaks(File.ReadAllText(file), all);
            Status.Text = after == 0
                ? $"Saved {Path.GetFileName(file)}: request line, status, content type and sanitized body. Checked after saving: 0 of {all.Count} removed values present."
                : $"Saved file failed its check ({after} values present). Delete {Path.GetFileName(file)}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
        { Status.Text = "Unable to export: " + ex.Message; }
    }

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
            var result = await Task.Run(() => ContractDrift.Compare(before, after, token.Token), token.Token);
            token.Token.ThrowIfCancellationRequested();
            Output.Text = ContractDrift.Report(result);
            int breaking = result.Count(c => c.Breaking);
            Status.Text = breaking == 0 ? "No breaking contract changes. Values are not shown." : $"{breaking} breaking contract changes. Values are not shown.";
        }
        catch (OperationCanceledException) { Status.Text = "Cancelled. No result claimed."; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
        { Status.Text = "Unable to complete: " + ex.Message; }
        finally
        {
            operation = null;
            Run.IsEnabled = true;
            Cancel.IsEnabled = false;
        }
    }
}
