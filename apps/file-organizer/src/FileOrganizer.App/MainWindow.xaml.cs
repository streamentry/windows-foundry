using FileOrganizer.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FileOrganizer.App;

public sealed partial class MainWindow : Window
{
    private MovePlan? plan;
    public MainWindow() => InitializeComponent();

    private static MoveJournal Journal() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WindowsFoundry", "file-organizer", "move-journal"));

    private static bool ExpectedFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private void Busy(bool busy)
    {
        Scan.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = Recovery.IsEnabled = !busy;
        Move.IsEnabled = !busy && plan is not null && plan.Items.Any(x => !x.Conflict);
    }

    private async void ScanClicked(object sender, RoutedEventArgs e)
    {
        plan = null;
        Results.ItemsSource = null;
        Busy(true);
        Status.Text = "Scanning...";
        try
        {
            string path = Folder.Text.Trim();
            var snapshot = await Task.Run(() => Organizer.Preview(path));
            plan = snapshot;
            Results.ItemsSource = snapshot.Items.Select(x =>
                $"{Path.GetFileName(x.Source)}  →  {Path.GetRelativePath(snapshot.Root, x.Destination)}{(x.Conflict ? " (conflict)" : "")}").ToArray();
            int count = snapshot.Items.Count(x => !x.Conflict);
            Status.Text = $"{count} eligible; {snapshot.Items.Count - count} conflicts. Preview only.";
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = ex.Message; }
        finally { Busy(false); }
    }

    private async void InvoicesClicked(object sender, RoutedEventArgs e)
    {
        plan = null;
        Busy(true);
        Results.ItemsSource = null;
        Status.Text = "Reviewing labeled invoice text...";
        try
        {
            string path = Folder.Text.Trim();
            var rows = await Task.Run(() => InvoiceIntake.ReviewFolder(path));
            Results.ItemsSource = rows.Select(x =>
                $"{x.File} — {(x.RequiresReview ? "Review required" : "Labels parsed; verify against source")}\n" +
                string.Join("\n", x.Evidence.Select(v => $"  L{v.Line} {v.Field}: {v.Value}").Concat(x.Problems.Select(p => "  ! " + p)))).ToArray();
            Status.Text = $"{rows.Count} text files; {rows.Count(x => x.RequiresReview)} require review. No files moved. PDF/OCR and export are pending.";
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = ex.Message; }
        finally { Busy(false); }
    }

    private async void MoveClicked(object sender, RoutedEventArgs e)
    {
        var snapshot = plan;
        if (snapshot is null) return;
        Busy(true);
        try
        {
            string current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Folder.Text.Trim()));
            if (!string.Equals(current, snapshot.Root, StringComparison.OrdinalIgnoreCase))
            { plan = null; Status.Text = "Folder changed. Preview again."; return; }
            var confirm = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, Title = "Move files?",
                Content = $"Move up to {snapshot.Items.Count(x => !x.Conflict)} files inside {snapshot.Root}. Existing files will not be overwritten. The latest batch can be reviewed and recovered if files remain unchanged.",
                PrimaryButtonText = "Move", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;
            plan = null;
            Status.Text = "Recording recovery information and moving files...";
            var outcomes = await Task.Run(() => Journal().Apply(snapshot));
            Results.ItemsSource = outcomes.Select(x => $"{x.File} — {(x.Moved ? "Moved to " : "Skipped: ")}{x.Message}").ToArray();
            Status.Text = $"{outcomes.Count(x => x.Moved)} moved; {outcomes.Count(x => !x.Moved)} skipped. Recover last batch to inspect or undo.";
        }
        catch (Exception ex) when (ExpectedFailure(ex))
        { plan = null; Status.Text = ex.Message + " Review the last batch before continuing."; }
        finally { Busy(false); }
    }

    private void ShowRecovery(RecoveryBatch report)
    {
        Results.ItemsSource = report.Entries.Select(x =>
            $"{x.File} — {x.State}\n{ x.Destination}: {x.Detail}").ToArray();
        Status.Text = $"{(report.Finished ? "Batch" : "Interrupted batch")}: {report.CanRestore} recoverable; {report.NeedsReview} need manual review.";
    }

    private async void RecoveryClicked(object sender, RoutedEventArgs e)
    {
        plan = null;
        Busy(true);
        try
        {
            string path = Folder.Text.Trim();
            var report = await Task.Run(() => Journal().InspectLatest(path));
            if (report is null)
            { Results.ItemsSource = null; Status.Text = "No recorded batch for this folder."; return; }
            ShowRecovery(report);
            if (report.CanRestore == 0 && report.Finished) return;
            var confirm = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, Title = "Recover last batch?",
                Content = $"Restore {report.CanRestore} unchanged files to their original paths. {report.NeedsReview} ambiguous files will be left untouched. Existing files are never overwritten.",
                PrimaryButtonText = "Recover", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;
            Status.Text = "Recovering verified files...";
            var recovered = await Task.Run(() => Journal().UndoLatest(path, report.Id));
            ShowRecovery(recovered);
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = ex.Message; }
        finally { Busy(false); }
    }
}
