using FileOrganizer.Core;
using FileOrganizer.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FileOrganizer.App;

public sealed partial class MainWindow : Window
{
    private MovePlan? plan;
    private InvoiceBatch? invoiceBatch;
    public MainWindow() => InitializeComponent();

    private static MoveJournal Journal() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WindowsFoundry", "file-organizer", "move-journal"));

    private static bool ExpectedFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private void Busy(bool busy)
    {
        Scan.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = Recovery.IsEnabled = !busy;
        Export.IsEnabled = !busy && invoiceBatch is not null && invoiceBatch.Documents.Count > 0;
        Move.IsEnabled = !busy && plan is not null && plan.Items.Any(x => !x.Conflict);
    }

    private async void ScanClicked(object sender, RoutedEventArgs e)
    {
        plan = null;
        invoiceBatch = null;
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
        invoiceBatch = null;
        Busy(true);
        Results.ItemsSource = null;
        Status.Text = "Scanning invoice inbox locally...";
        try
        {
            string path = Folder.Text.Trim();
            var convention = DateOrder.SelectedIndex switch { 1 => DateConvention.DayFirst, 2 => DateConvention.MonthFirst, _ => DateConvention.Unknown };
            bool ocr = DocumentText.IsAvailable;
            int read = 0;
            var queue = DispatcherQueue;
            Func<string, CancellationToken, InvoiceReview>? reader = !ocr ? null : (file, token) =>
            {
                int n = Interlocked.Increment(ref read);
                queue.TryEnqueue(() => Status.Text = $"Reading document {n} locally with Windows OCR (two passes)…");
                var (first, second) = DocumentText.ReadTwice(file, token);
                string name = Path.GetFileName(file);
                // OCR values are pre-filled for confirmation, never accepted automatically.
                return InvoiceTextExtractor.Prefill(InvoiceTextExtractor.Agree(
                    InvoiceTextExtractor.Extract(name, first, convention, fromOcr: true),
                    InvoiceTextExtractor.Extract(name, second, convention, fromOcr: true)));
            };
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var batch = await Task.Run(() => InvoiceReconciliation.Scan(path, reader));
            invoiceBatch = batch;
            Results.ItemsSource = batch.Documents.OrderByDescending(x => x.RequiresReview).Select(x =>
                $"{x.Review.File} — {(x.RequiresReview ? "Review required" : "Parsed; unverified")}\n" +
                string.Join("\n", x.Review.Evidence.Select(v => $"  {(v.Page > 0 ? $"p{v.Page} " : "")}L{v.Line} {v.Field}: {v.Value}" + (v.Source is { } s ? $"   ⟵ \"{s}\"" : ""))
                    .Concat(x.Issues().Select(p => "  ! " + p))
                    .Concat(x.Sha256 is { } hash ? new[] { $"  SHA-256: {hash}" } : Array.Empty<string>()))).ToArray();
            int same = batch.Documents.Count(x => x.SameInvoiceOtherFile);
            Status.Text = $"{batch.Documents.Count} files · {batch.ReviewCount} review · {batch.DuplicateCount} byte copies · {same} same invoice in another file · {batch.ConflictCount} identity conflicts · {clock.Elapsed.TotalSeconds:F1} s. " +
                (ocr ? "PDF and image text read locally and pre-filled for you to confirm; nothing uploaded. No files moved." : "No Windows OCR language installed: PDFs and images are fingerprinted only. No files moved.");
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = ex.Message; }
        finally { Busy(false); }
    }

    private async void ExportClicked(object sender, RoutedEventArgs e)
    {
        var batch = invoiceBatch;
        if (batch is null) return;
        Busy(true);
        try
        {
            string current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Folder.Text.Trim()));
            if (!string.Equals(current, batch.Root, StringComparison.OrdinalIgnoreCase))
            {
                invoiceBatch = null;
                Status.Text = "Folder changed. Scan invoices again.";
                return;
            }
            var path = new TextBox
            {
                Header = "New CSV file path",
                Text = Path.Combine(batch.Root, $"invoice-reconciliation-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv")
            };
            var confirm = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, Title = "Export review snapshot",
                Content = new StackPanel
                {
                    Spacing = 12,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "Includes filenames, proposed invoice fields, line evidence and review reasons. Choose a trusted local destination. Not an approved accounting import.",
                            TextWrapping = TextWrapping.Wrap
                        },
                        path
                    }
                },
                PrimaryButtonText = "Save new CSV", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;
            string destination = path.Text.Trim();
            string saved = await Task.Run(() => ReconciliationCsv.SaveNew(batch, destination));
            Status.Text = $"Exported {batch.Documents.Count} snapshot rows to {saved}";
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = ex.Message; }
        finally { Busy(false); }
    }

    private async void MoveClicked(object sender, RoutedEventArgs e)
    {
        var snapshot = plan;
        if (snapshot is null) return;
        invoiceBatch = null;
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
        invoiceBatch = null;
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
