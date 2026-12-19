using System.Globalization;
using DuplicateFinder.Core;
using DuplicateFinder.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DuplicateFinder.App;

public sealed partial class MainWindow : Window
{
    private sealed class Row(Review review, string path)
    {
        public Review Review { get; } = review;
        public string Path { get; } = path;
        public override string ToString() => $"{Label(Review.Class)}: {Review.Incoming}{(Review.Match is null ? "" : " ↔ " + Review.Match)}. {Review.Reason}";
    }

    private CancellationTokenSource? operation;
    private string? reviewedImport;

    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        Closed += (_, _) => operation?.Cancel();
    }

    private static string Label(PhotoClass kind) => kind switch
    {
        PhotoClass.ExactCopy => "Already archived (identical)",
        PhotoClass.EditedCopy => "Already archived (edited copy)",
        PhotoClass.PossibleEdit => "Probably archived, copied to be safe",
        PhotoClass.SimilarShot => "Similar but a separate shot",
        PhotoClass.Companion => "RAW/JPEG partner",
        PhotoClass.Missing => "Not in archive",
        _ => "Could not be read",
    };

    private static string Count(int n, string one, string many) => n.ToString("N0", CultureInfo.CurrentCulture) + " " + (n == 1 ? one : many);

    private void CancelClicked(object sender, RoutedEventArgs e) => operation?.Cancel();

    private void Busy(bool busy)
    {
        Run.IsEnabled = !busy;
        Cancel.IsEnabled = busy;
        CopyButton.IsEnabled = !busy && reviewedImport is not null && Results.SelectedItems.Count > 0;
    }

    private async void RunClicked(object sender, RoutedEventArgs e)
    {
        if (operation is not null) return;
        using var token = new CancellationTokenSource();
        operation = token;
        reviewedImport = null;
        Busy(true);
        Results.ItemsSource = null;
        Summary.Text = "";
        var progress = new Progress<string>(message => Status.Text = message + "…");
        try
        {
            string incoming = Incoming.Text.Trim(), archive = Archive.Text.Trim();
            var result = await PhotoAudit.RunAsync(incoming, archive, PhotoReader.ReadAsync, progress, token.Token);
            string import = PhotoAudit.ValidateFolder(incoming);
            var rows = result.Reviews.OrderBy(r => r.CopyByDefault ? 0 : 1).ThenBy(r => r.Class).ThenBy(r => r.Incoming, StringComparer.CurrentCultureIgnoreCase)
                .Select(r => new Row(r, System.IO.Path.Combine(import, r.Incoming))).ToList();
            reviewedImport = import;
            Results.ItemsSource = rows;
            foreach (var row in rows.Where(r => r.Review.CopyByDefault)) Results.SelectedItems.Add(row);
            if (string.IsNullOrWhiteSpace(Destination.Text))
                Destination.Text = System.IO.Path.Combine(PhotoAudit.ValidateFolder(archive), "Imported " + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            var counts = result.Reviews.GroupBy(r => r.Class).OrderBy(g => g.Key).Select(g => $"{Label(g.Key)} {g.Count().ToString("N0", CultureInfo.CurrentCulture)}");
            Summary.Text = $"{Count(result.Reviews.Count, "import file", "import files")} checked against {Count(result.ArchiveFiles, "archive file", "archive files")}. " + string.Join("; ", counts) + "."
                + (result.Notes.Count == 0 ? "" : $" {Count(result.Notes.Count, "item was", "items were")} not compared: " + string.Join("; ", result.Notes.Take(5)) + (result.Notes.Count > 5 ? "; …" : ""));
            int selected = rows.Count(r => r.Review.CopyByDefault);
            Status.Text = $"Review ready. {Count(selected, "photo is", "photos are")} selected to copy; files already in the archive are not. Nothing has been changed.";
        }
        catch (OperationCanceledException) { Status.Text = "Cancelled. No result claimed and nothing changed."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
        { Status.Text = "Unable to review: " + ex.Message; }
        finally
        {
            operation = null;
            Busy(false);
        }
    }

    private void ResultsSelectionChanged(object sender, SelectionChangedEventArgs e) =>
        CopyButton.IsEnabled = operation is null && reviewedImport is not null && Results.SelectedItems.Count > 0;

    private async void CopyClicked(object sender, RoutedEventArgs e)
    {
        if (operation is not null || reviewedImport is null) return;
        var items = Results.SelectedItems.OfType<Row>().Where(r => r.Review.Class != PhotoClass.Unreadable).Select(r => (r.Path, r.Review.Class)).ToArray();
        string destination = Destination.Text.Trim();
        if (items.Length == 0) { Status.Text = "Select at least one photo to copy."; return; }
        if (!System.IO.Path.IsPathFullyQualified(destination) || destination.StartsWith(@"\\", StringComparison.Ordinal)) { Status.Text = "Enter a full local folder for the copies."; return; }
        string full = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(destination));
        if (full.Equals(reviewedImport, StringComparison.OrdinalIgnoreCase) || full.StartsWith(reviewedImport + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        { Status.Text = "Choose a destination outside the import folder."; return; }
        using var token = new CancellationTokenSource();
        operation = token;
        Busy(true);
        Status.Text = $"Copying {Count(items.Length, "photo", "photos")} and verifying each copy…";
        try
        {
            var report = await Task.Run(() => CopyPlan.Execute(items, full, token.Token), token.Token);
            int copied = report.Results.Count(r => r.Copied), present = report.Results.Count(r => r.AlreadyThere);
            var failed = report.Results.Where(r => r.Failed).ToArray();
            string manifest = System.IO.Path.GetFileName(report.Manifest);
            Status.Text = $"Copied and verified {Count(copied, "photo", "photos")} into {full}."
                + (present == 0 ? "" : $" {Count(present, "photo was", "photos were")} already there with identical bytes and not copied again.")
                + (failed.Length == 0 ? "" : $" {Count(failed.Length, "copy", "copies")} failed: " + string.Join("; ", failed.Take(3).Select(r => System.IO.Path.GetFileName(r.Source) + " — " + r.Result)) + ".")
                + $" {manifest} lists every file with its SHA-256. The import folder was not changed.";
        }
        catch (OperationCanceledException) { Status.Text = "Copy cancelled. Copies already finished were verified and kept; no manifest was written for this run."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        { Status.Text = "Unable to copy: " + ex.Message; }
        finally
        {
            operation = null;
            Busy(false);
        }
    }
}
