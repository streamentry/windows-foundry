using FileOrganizer.Core;
using FileOrganizer.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FileOrganizer.App;

public sealed partial class MainWindow : Window
{
    private sealed class DocRow(InvoiceDocument document)
    {
        public InvoiceDocument Document { get; } = document;
        public ConfirmedInvoice? Confirmed { get; set; }
        public string? Filed { get; set; }
        public string File => Document.Review.File;
        public bool CanConfirm => Document.Sha256 is not null && Filed is null;
        public override string ToString()
        {
            string state = Filed is not null ? "Filed as " + Filed
                : Confirmed is not null ? $"Confirmed: {Confirmed.Date} · {Confirmed.Supplier} · {Confirmed.InvoiceId} · {Confirmed.Currency} {Confirmed.Total}"
                : !CanConfirm ? "Cannot be filed: " + string.Join(" ", Document.Issues().Take(1))
                : Document.RequiresReview ? "To confirm: " + string.Join(" ", Document.Issues().Take(2)) : "To confirm";
            return $"{File} — {state}";
        }
    }

    private static readonly string[] FieldNames = ["Supplier", "Invoice ID", "Date", "Currency", "Total"];
    private MovePlan? plan;
    private InvoiceBatch? invoiceBatch;
    private List<DocRow> rows = [];
    private DocRow? current;
    private IReadOnlyList<MoveResult> filedResults = [];
    private IReadOnlyDictionary<string, string> filingProblems = new Dictionary<string, string>();
    private static readonly string MemoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsFoundry", "file-organizer", "supplier-memory.tsv");
    private readonly SupplierMemory memory = LoadMemory();
    public MainWindow() => InitializeComponent();

    private static SupplierMemory LoadMemory()
    {
        try { return SupplierMemory.Load(MemoryPath); }
        catch (Exception ex) when (ExpectedFailure(ex)) { return new SupplierMemory(); }
    }

    private static MoveJournal Journal() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WindowsFoundry", "file-organizer", "move-journal"));

    private static bool ExpectedFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private TextBox[] Boxes => [SupplierBox, IdBox, DateBox, CurrencyBox, TotalBox];

    private void Busy(bool busy)
    {
        Scan.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = Recovery.IsEnabled = !busy;
        Export.IsEnabled = !busy && invoiceBatch is not null && invoiceBatch.Documents.Count > 0;
        Move.IsEnabled = !busy && plan is not null && plan.Items.Any(x => !x.Conflict);
        FileInvoices.IsEnabled = !busy && invoiceBatch is not null && rows.Any(r => r.Confirmed is not null && r.Filed is null);
        Handoff.IsEnabled = !busy && invoiceBatch is not null && rows.Any(r => r.Confirmed is not null);
        ConfirmButton.IsEnabled = SkipButton.IsEnabled = !busy && current is not null && current.CanConfirm;
    }

    private void ShowInvoiceMode(bool on)
    {
        ConfirmPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        ConfirmColumn.Width = on ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Results.SelectionMode = on ? ListViewSelectionMode.Single : ListViewSelectionMode.None;
        if (!on) { rows = []; current = null; }
    }

    private void RefreshRows(DocRow? select)
    {
        Results.ItemsSource = null;
        Results.ItemsSource = rows;
        if (select is not null) Results.SelectedItem = select;
    }

    private async void ScanClicked(object sender, RoutedEventArgs e)
    {
        plan = null;
        invoiceBatch = null;
        ShowInvoiceMode(false);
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
        ShowInvoiceMode(false);
        filedResults = [];
        filingProblems = new Dictionary<string, string>();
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
            rows = batch.Documents.OrderBy(d => d.Sha256 is null).ThenBy(d => d.Review.File, StringComparer.CurrentCultureIgnoreCase).Select(d => new DocRow(d)).ToList();
            ShowInvoiceMode(true);
            RefreshRows(rows.FirstOrDefault(r => r.CanConfirm));
            int same = batch.Documents.Count(x => x.SameInvoiceOtherFile);
            Status.Text = $"{batch.Documents.Count} files · {rows.Count(r => r.CanConfirm)} to confirm · {batch.DuplicateCount} byte copies · {same} same invoice in another file · {batch.ConflictCount} identity conflicts · {clock.Elapsed.TotalSeconds:F1} s. " +
                (ocr ? "Values were read locally and pre-filled; confirm each with Enter. Nothing uploaded, no files moved." : "No Windows OCR language installed: PDFs and images are fingerprinted only; enter values by hand. No files moved.");
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = ex.Message; }
        finally { Busy(false); }
    }

    private string? Prefilled(InvoiceDocument doc, string field) =>
        InvoiceFiling.Prefill(doc.Review, field) ?? (field == "Supplier" ? memory.Suggest(doc.Review.SenderKeys)?.Supplier : null);

    /// <summary>Why the supplier was pre-filled from memory, shown with the document's evidence.</summary>
    private string? MemoryReason(InvoiceDocument doc) =>
        InvoiceFiling.Prefill(doc.Review, "Supplier") is null && memory.Suggest(doc.Review.SenderKeys) is { } s
            ? $"• Supplier: '{s.Supplier}' suggested because you confirmed it before for {string.Join(", ", s.Keys.Select(k => k[(k.IndexOf(':') + 1)..]))}; confirm."
            : null;

    private void ResultsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        current = Results.SelectedItem as DocRow;
        if (current is null) { ConfirmTitle.Text = ""; SourceText.Text = ""; Busy(false); return; }
        var doc = current.Document;
        ConfirmTitle.Text = current.File;
        var c = current.Confirmed;
        string?[] values = c is not null ? [c.Supplier, c.InvoiceId, c.Date, c.Currency, c.Total] : FieldNames.Select(f => Prefilled(doc, f)).ToArray();
        for (int i = 0; i < Boxes.Length; i++) Boxes[i].Text = values[i] ?? "";
        string? why = MemoryReason(doc);
        SourceText.Text = string.Join("\n", doc.Review.Evidence.Select(v => $"{(v.Page > 0 ? $"Page {v.Page}, " : "")}row {v.Line} — {v.Field.Replace(" (candidate)", "", StringComparison.Ordinal)}: {v.Value}" + (v.Source is { } s && s != v.Value ? $"  (source: \"{s}\")" : ""))
            .Concat(doc.Issues().Where(p => why is null || !p.StartsWith("Supplier: not labeled", StringComparison.Ordinal)).Select(p => "• " + p))
            .Concat(why is not null ? [why] : []));
        Busy(false);
        if (current.CanConfirm) Boxes.FirstOrDefault(b => b.Text.Length == 0)?.Focus(FocusState.Programmatic);
    }

    private void ConfirmClicked(object sender, RoutedEventArgs e)
    {
        var row = current;
        if (row is null || !row.CanConfirm) return;
        string[] values = Boxes.Select(b => b.Text.Trim()).ToArray();
        var problems = InvoiceFiling.Validate(values[0], values[1], values[2], values[3], values[4]);
        if (problems.Count > 0)
        {
            Status.Text = "Not confirmed: " + string.Join(" ", problems);
            int bad = Array.FindIndex(FieldNames, f => problems[0].StartsWith(f + ":", StringComparison.Ordinal));
            Boxes[Math.Max(0, bad)].Focus(FocusState.Programmatic);
            return;
        }
        bool edited = FieldNames.Select(f => Prefilled(row.Document, f) ?? "").Where((p, i) => p != values[i]).Any();
        row.Confirmed = new(row.File, row.Document.Sha256!, values[0], values[1], values[2], values[3], values[4], edited);
        if (memory.Learn(row.Document.Review.SenderKeys, values[0]))
        {
            try { memory.Save(MemoryPath); }
            catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = "Supplier memory could not be saved: " + ex.Message; }
        }
        var next = rows.Skip(rows.IndexOf(row) + 1).Concat(rows).FirstOrDefault(r => r.CanConfirm && r.Confirmed is null);
        RefreshRows(next ?? row);
        int done = rows.Count(r => r.Confirmed is not null), open = rows.Count(r => r.CanConfirm && r.Confirmed is null);
        Status.Text = $"Confirmed {row.File}{(edited ? " (with your corrections)" : "")}. {done} confirmed, {open} left to confirm." + (open == 0 ? " Use File confirmed to rename them into Filed." : "");
        Busy(false);
    }

    private void SkipClicked(object sender, RoutedEventArgs e)
    {
        var row = current;
        if (row is null || !row.CanConfirm) return;
        bool withdrawn = row.Confirmed is not null;
        row.Confirmed = null;
        var next = rows.Skip(rows.IndexOf(row) + 1).Concat(rows).FirstOrDefault(r => r != row && r.CanConfirm && r.Confirmed is null);
        RefreshRows(next ?? row);
        Status.Text = withdrawn ? $"{row.File} will not be filed; it stays where it is." : $"Skipped {row.File}; it stays where it is.";
        Busy(false);
    }

    private bool SameFolder(string root)
    {
        string now = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Folder.Text.Trim()));
        return string.Equals(now, root, StringComparison.OrdinalIgnoreCase);
    }

    private async void FileInvoicesClicked(object sender, RoutedEventArgs e)
    {
        var batch = invoiceBatch;
        if (batch is null) return;
        var toFile = rows.Where(r => r.Confirmed is not null && r.Filed is null).Select(r => r.Confirmed!).ToArray();
        if (toFile.Length == 0) return;
        Busy(true);
        try
        {
            if (!SameFolder(batch.Root)) { Status.Text = "Folder changed. Run Invoice review again."; return; }
            var filing = await Task.Run(() => InvoiceFiling.Plan(batch.Root, toFile));
            var ready = filing.Moves.Items.Where(i => !i.Conflict).ToArray();
            var lines = ready.Take(8).Select(i => $"{Path.GetFileName(i.Source)} → {Path.GetRelativePath(batch.Root, i.Destination)}")
                .Concat(filing.Problems.Take(8).Select(p => $"Held back: {p.Key} — {p.Value}"));
            var confirm = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, Title = $"File {ready.Length} confirmed invoice{(ready.Length == 1 ? "" : "s")}?",
                Content = new ScrollViewer
                {
                    MaxHeight = 360,
                    Content = new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap,
                        Text = $"Each file is renamed to its date, supplier and invoice ID inside {InvoiceFiling.Folder}\\YYYY-MM in this folder. Nothing is overwritten, and Undo batches restores the original names, newest batch first.\n\n" + string.Join("\n", lines)
                    }
                },
                PrimaryButtonText = "File", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            };
            if (ready.Length == 0) { Status.Text = "Nothing can be filed: " + string.Join(" ", filing.Problems.Select(p => $"{p.Key}: {p.Value}")); filingProblems = filing.Problems; return; }
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;
            Status.Text = "Recording recovery information and filing…";
            var results = await Task.Run(() => Journal().Apply(filing.Moves));
            foreach (var r in results.Where(r => r.Moved))
                if (rows.FirstOrDefault(x => x.File == r.File) is { } row) row.Filed = r.Message;
            filedResults = filedResults.Concat(results).ToArray();
            filingProblems = filing.Problems;
            RefreshRows(current);
            int moved = results.Count(r => r.Moved);
            Status.Text = $"Filed {moved} invoice{(moved == 1 ? "" : "s")}; {toFile.Length - moved} held back. Undo batches undoes this. Export handoff CSV lists every file.";
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = ex.Message + " Review the last batch before continuing."; }
        finally { Busy(false); }
    }

    private async Task<string?> AskForCsv(string title, string body, string suggested)
    {
        var path = new TextBox { Header = "New CSV file path", Text = suggested };
        var confirm = new ContentDialog
        {
            XamlRoot = Root.XamlRoot, Title = title,
            Content = new StackPanel { Spacing = 12, Children = { new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap }, path } },
            PrimaryButtonText = "Save new CSV", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
        };
        return await confirm.ShowAsync() == ContentDialogResult.Primary ? path.Text.Trim() : null;
    }

    private async void HandoffClicked(object sender, RoutedEventArgs e)
    {
        var batch = invoiceBatch;
        if (batch is null) return;
        Busy(true);
        try
        {
            var confirmed = rows.Where(r => r.Confirmed is not null).Select(r => r.Confirmed!).ToArray();
            string? destination = await AskForCsv("Export handoff CSV",
                "One row per file: confirmed values, original and filed names, SHA-256, and why any file was not confirmed or filed. For review; not an approved accounting import.",
                Path.Combine(batch.Root, $"invoice-handoff-{DateTime.Now:yyyy-MM-dd-HHmmss}.csv"));
            if (destination is null) return;
            var results = filedResults;
            var problems = filingProblems;
            string saved = await Task.Run(() => InvoiceFiling.SaveHandoff(batch, confirmed, results, problems, destination));
            Status.Text = $"Saved handoff for {batch.Documents.Count} files ({confirmed.Length} confirmed, {rows.Count(r => r.Filed is not null)} filed) to {saved}";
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
            if (!SameFolder(batch.Root))
            {
                invoiceBatch = null;
                Status.Text = "Folder changed. Scan invoices again.";
                return;
            }
            string? destination = await AskForCsv("Export review snapshot",
                "Includes filenames, proposed invoice fields, line evidence and review reasons. Choose a trusted local destination. Not an approved accounting import.",
                Path.Combine(batch.Root, $"invoice-reconciliation-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv"));
            if (destination is null) return;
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
            if (!SameFolder(snapshot.Root)) { plan = null; Status.Text = "Folder changed. Preview again."; return; }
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
            Status.Text = $"{outcomes.Count(x => x.Moved)} moved; {outcomes.Count(x => !x.Moved)} skipped. Undo batches to inspect or undo.";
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
        ShowInvoiceMode(false);
        Busy(true);
        try
        {
            string path = Folder.Text.Trim();
            var report = await Task.Run(() => Journal().InspectRecoverable(path));
            if (report is null)
            { Results.ItemsSource = null; Status.Text = "No recorded batch for this folder."; return; }
            ShowRecovery(report);
            if (report.CanRestore == 0 && report.Finished) return;
            var confirm = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, Title = report.Finished ? "Undo this batch?" : "Recover interrupted batch?",
                Content = $"Restore {report.CanRestore} unchanged files to their original paths. {report.NeedsReview} ambiguous files will be left untouched. Existing files are never overwritten. Undo again afterwards to step back to the batch before it.",
                PrimaryButtonText = "Recover", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;
            Status.Text = "Recovering verified files...";
            var recovered = await Task.Run(() => Journal().UndoBatch(path, report.Id));
            ShowRecovery(recovered);
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = ex.Message; }
        finally { Busy(false); }
    }
}
