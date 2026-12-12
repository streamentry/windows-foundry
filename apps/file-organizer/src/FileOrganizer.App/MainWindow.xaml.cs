using FileOrganizer.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FileOrganizer.App;

public sealed partial class MainWindow : Window
{
    private MovePlan? plan;
    public MainWindow() => InitializeComponent();

    private async void ScanClicked(object sender, RoutedEventArgs e)
    {
        plan = null;
        Results.ItemsSource = null;
        Scan.IsEnabled = Move.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = false;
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
            Move.IsEnabled = count > 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { Status.Text = ex.Message; }
        finally { Scan.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = true; }
    }

    private async void InvoicesClicked(object sender, RoutedEventArgs e)
    {
        plan = null;
        Scan.IsEnabled = Move.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = false;
        Results.ItemsSource = null;
        Status.Text = "Reviewing explicitly labeled UTF-8 invoice text...";
        try
        {
            string path = Folder.Text.Trim();
            var rows = await Task.Run(() => InvoiceIntake.ReviewFolder(path));
            Results.ItemsSource = rows.Select(x =>
                $"{x.File} — {(x.RequiresReview ? "Review required" : "Labels parsed; verify against source")}\n" +
                string.Join("\n", x.Evidence.Select(v => $"  L{v.Line} {v.Field}: {v.Value}").Concat(x.Problems.Select(p => "  ! " + p)))).ToArray();
            Status.Text = $"{rows.Count} text files; {rows.Count(x => x.RequiresReview)} require review. No files moved. PDF/OCR and reconciliation export are not yet implemented.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { Status.Text = ex.Message; }
        finally { Scan.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = true; }
    }

    private async void MoveClicked(object sender, RoutedEventArgs e)
    {
        var snapshot = plan;
        if (snapshot is null) return;
        Scan.IsEnabled = Move.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = false;
        try
        {
            string current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Folder.Text.Trim()));
            if (!string.Equals(current, snapshot.Root, StringComparison.OrdinalIgnoreCase))
            { Status.Text = "Folder changed. Preview again."; return; }
            var confirm = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, Title = "Move files?",
                Content = $"Move {snapshot.Items.Count(x => !x.Conflict)} files inside {snapshot.Root}. Existing files will not be overwritten. This prototype has no automatic undo.",
                PrimaryButtonText = "Move", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary)
            { Move.IsEnabled = true; return; }
            var outcomes = await Task.Run(() => Organizer.Apply(snapshot));
            Results.ItemsSource = outcomes.Select(x => $"{x.File} — {(x.Moved ? "Moved to " : "Skipped: ")}{x.Message}").ToArray();
            Status.Text = $"{outcomes.Count(x => x.Moved)} moved; {outcomes.Count(x => !x.Moved)} skipped. Preview again before moving more.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { Status.Text = ex.Message; }
        finally
        {
            Scan.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = true;
            if (!Move.IsEnabled) plan = null;
        }
    }
}
