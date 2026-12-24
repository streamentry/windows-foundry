using FileOrganizer.Core;
using FileOrganizer.Windows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.ApplicationModel.Resources;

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
            string state = Filed is not null ? L("RowFiled", Filed)
                : Confirmed is not null ? L("RowConfirmed", Confirmed.Date, Confirmed.Supplier, Confirmed.InvoiceId, Confirmed.Currency, Confirmed.Total)
                : !CanConfirm ? L("RowCannotFile", string.Join(" ", Document.Issues().Take(1).Select(Review)))
                : Document.RequiresReview ? L("RowToConfirmBecause", string.Join(" ", Document.Issues().Take(2).Select(Review))) : L("RowToConfirm");
            return L("RowFormat", File, state);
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
    // User-visible text comes from Strings/<language>/Resources.resw (en-US fallback). Review reasons and filing
    // problems from FileOrganizer.Core are English text built from ReviewText templates; Review() shows them in the
    // UI language, as are the core's error messages and recovery details. The handoff CSV stays English.
    private static readonly ResourceLoader Strings = new();
    private static string L(string key, params object?[] args) =>
        args.Length == 0 ? Strings.GetString(key) : string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.GetString(key), args);

    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        Title = L("WindowTitle");
        // A TextBox swallows Enter, so the Confirm button's Enter accelerator never fired while a field had focus:
        // after typing a missing value, Enter did nothing. Enter in any field now confirms, as the status line says.
        foreach (var box in Boxes)
            box.KeyDown += (s, e) =>
            {
                if (e.Key != global::Windows.System.VirtualKey.Enter || !ConfirmButton.IsEnabled) return;
                e.Handled = true;
                ConfirmClicked(s, new RoutedEventArgs());
            };
        // Nothing had focus until the first Tab; the folder is the first thing to fill in.
        Root.Loaded += (_, _) => FocusWhenReady(() => [Folder]);
    }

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

    private bool busyNow;

    // Idle for the Store review request: no batch running and no dialog or flyout open.
    private bool IsIdle() => !busyNow && Root.XamlRoot is { } root
        && Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count == 0;

    private void Busy(bool busy)
    {
        busyNow = busy;
        if (busy) StoreReview.Cancel();
        Scan.IsEnabled = Folder.IsEnabled = Invoices.IsEnabled = Recovery.IsEnabled = !busy;
        Export.IsEnabled = !busy && invoiceBatch is not null && invoiceBatch.Documents.Count > 0;
        Move.IsEnabled = !busy && plan is not null && plan.Items.Any(x => !x.Conflict);
        FileInvoices.IsEnabled = !busy && invoiceBatch is not null && rows.Any(r => r.Confirmed is not null && r.Filed is null);
        Handoff.IsEnabled = !busy && invoiceBatch is not null && rows.Any(r => r.Confirmed is not null);
        ConfirmButton.IsEnabled = SkipButton.IsEnabled = !busy && current is not null && current.CanConfirm;
    }

    // Confirm and Skip need 418 px at 96 dpi in el-GR, the longest pinned row measured, but at a 683 px window the 2 : 1
    // split leaves about 402 px, so Skip was cut off (long-labels-locales.ps1). The form takes 2 parts beside the list's
    // 1 but at least ConfirmFormMinWidth, while the list keeps at least ResultsMinWidth.
    private const double ConfirmFormMinWidth = 440, ResultsMinWidth = 160;

    // A client area narrower than CompactWidth or shorter than CompactHeight uses compact margins and spacing: 12 px page
    // margins and column spacing (from 24 and 16), 6 px rows (from 8) and 4 px between fields (from 6). The thresholds are
    // client sizes, which are smaller than the window sizes the gates name: a 720 px window and a 683 px window are both
    // under 700 px of client height, so both use the compact layout, and so does 640 x 720 (narrower than 660 px). With the regular 24 px
    // margins el-GR's Confirm and Skip (418 px) did not fit the form at 640 px. At 720 x 688 (a window maximized on a
    // 1366 x 768 screen) the title, the five values and the Total box show in every language tested
    // (long-labels-small-windows.ps1). The regular layout applies to taller windows and is gated at 1024 x 800
    // (layout-gates.ps1).
    private const double CompactWidth = 660, CompactHeight = 700;
    private static readonly Thickness RegularMargin = new(24), CompactMargin = new(12);

    private void RootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        bool compact = e.NewSize.Width < CompactWidth || e.NewSize.Height < CompactHeight;
        Root.Padding = compact ? CompactMargin : RegularMargin;
        Root.RowSpacing = compact ? 6 : 8;
        ContentGrid.ColumnSpacing = compact ? 12 : 16;
        ConfirmPanel.RowSpacing = compact ? 6 : 8;
        ConfirmFields.Spacing = compact ? 4 : 6;
        UpdateConfirmMinWidth(e.NewSize.Width);
    }

    private void UpdateConfirmMinWidth(double windowWidth)
    {
        double room = windowWidth - Root.Padding.Left - Root.Padding.Right - ContentGrid.ColumnSpacing - ResultsMinWidth;
        ConfirmColumn.MinWidth = ConfirmPanel.Visibility == Visibility.Visible ? Math.Clamp(room, 0, ConfirmFormMinWidth) : 0;
    }

    private void ShowInvoiceMode(bool on)
    {
        ConfirmPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        ConfirmColumn.Width = on ? new GridLength(2, GridUnitType.Star) : new GridLength(0);
        UpdateConfirmMinWidth(Root.ActualWidth);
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
        Status.Text = L("StatusScanning");
        try
        {
            string path = Folder.Text.Trim();
            var snapshot = await Task.Run(() => Organizer.Preview(path));
            plan = snapshot;
            Results.ItemsSource = snapshot.Items.Select(x =>
                L(x.Conflict ? "PreviewRowConflict" : "PreviewRow", Path.GetFileName(x.Source), Path.GetRelativePath(snapshot.Root, x.Destination))).ToArray();
            int count = snapshot.Items.Count(x => !x.Conflict);
            Status.Text = L("StatusPreview", count, snapshot.Items.Count - count);
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = Review(ex.Message); }
        finally
        {
            Busy(false);
            // After a preview the next step is Move; with nothing to move (or an error), Preview again.
            FocusWhenReady(() => [Move, Scan, Folder]);
        }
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
        Status.Text = L("StatusScanningInvoices");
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
                queue.TryEnqueue(() => Status.Text = L("StatusReadingDocument", n));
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
            Status.Text = L("StatusInvoiceSummary", batch.Documents.Count, rows.Count(r => r.CanConfirm), batch.DuplicateCount, same, batch.ConflictCount, clock.Elapsed.TotalSeconds) + " " +
                L(ocr ? "StatusOcrReady" : "StatusNoOcr");
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = Review(ex.Message); }
        finally { Busy(false); }
        FocusForm();
    }

    /// <summary>Shows a core review message in the UI language; text that no template matches is shown as is.</summary>
    private static string Review(string message)
    {
        if (!ReviewText.TryParse(message, out string key, out string[] args)) return message;
        string format;
        try { format = Strings.GetString("Review" + key); }
        catch (Exception) { return message; } // A key missing from every resource file: keep the English text.
        if (format.Length == 0) return message;
        object[] values = args.Select((a, i) => (object)(i != 0 ? a
            : ReviewText.FieldFirst.Contains(key) ? FieldLabel(a)
            : ReviewText.Nested.Contains(key) ? Review(a) : a)).ToArray();
        return string.Format(System.Globalization.CultureInfo.CurrentCulture, format, values);
    }

    /// <summary>Localized name of a review field ("Supplier", "Invoice ID" ...), keeping "(candidate)" evidence readable.</summary>
    private static string FieldLabel(string field)
    {
        string name = field.Replace(" (candidate)", "", StringComparison.Ordinal);
        int i = Array.IndexOf(FieldNames, name);
        return i < 0 ? name : L("Field" + FieldNames[i].Replace(" ", "", StringComparison.Ordinal));
    }

    private string? Prefilled(InvoiceDocument doc, string field) =>
        InvoiceFiling.Prefill(doc.Review, field) ?? (field == "Supplier" ? memory.Suggest(doc.Review.SenderKeys)?.Supplier : null);

    /// <summary>Why the supplier was pre-filled from memory, shown with the document's evidence.</summary>
    private string? MemoryReason(InvoiceDocument doc) =>
        InvoiceFiling.Prefill(doc.Review, "Supplier") is null && memory.Suggest(doc.Review.SenderKeys) is { } s
            ? "• " + L("MemoryReason", s.Supplier, string.Join(", ", s.Keys.Select(k => k[(k.IndexOf(':') + 1)..])))
            : null;

    private void ResultsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        current = Results.SelectedItem as DocRow;
        ToolTipService.SetToolTip(ConfirmTitle, current?.File); // The title trims a long file name; the tooltip shows all of it.
        if (current is null) { ConfirmTitle.Text = ""; SourceText.Text = ""; Busy(false); return; }
        var doc = current.Document;
        ConfirmTitle.Text = current.File;
        ConfirmScroll.ChangeView(null, 0, null, true); // Each invoice's form starts at its title.
        var c = current.Confirmed;
        string?[] values = c is not null ? [c.Supplier, c.InvoiceId, c.Date, c.Currency, c.Total] : FieldNames.Select(f => Prefilled(doc, f)).ToArray();
        for (int i = 0; i < Boxes.Length; i++) Boxes[i].Text = values[i] ?? "";
        string? why = MemoryReason(doc);
        SourceText.Text = string.Join("\n", doc.Review.Evidence.Select(v => (v.Page > 0 ? L("EvidencePageRow", v.Page, v.Line, FieldLabel(v.Field), v.Value) : L("EvidenceRow", v.Line, FieldLabel(v.Field), v.Value)) + (v.Source is { } s && s != v.Value ? L("EvidenceSource", s) : ""))
            .Concat(doc.Issues().Where(p => why is null || !p.StartsWith("Supplier: not labeled", StringComparison.Ordinal)).Select(p => "• " + Review(p)))
            .Concat(why is not null ? [why] : []));
        Busy(false);
    }

    /// <summary>
    /// Puts keyboard focus on the next thing to do for the selected invoice: its first empty field, otherwise
    /// "Confirm and next". Called after reading a batch and after each confirm or skip, so Enter always confirms.
    /// Without it, disabling the pressed button while busy sent focus to the Settings button, and Enter opened Settings.
    /// Not called on selection changes, so arrowing through the list keeps focus in the list.
    /// </summary>
    private void FocusForm() => FocusWhenReady(() =>
        current is not { CanConfirm: true } || ConfirmPanel.Visibility != Visibility.Visible ? []
            : [Boxes.FirstOrDefault(b => b.Text.Length == 0) ?? (Control)ConfirmButton], ShowFormTitle);

    /// <summary>
    /// Scrolls the confirm form back to its title once focus has landed, when the focused field still fits below the
    /// title. Focusing a control scrolled the form just far enough to show it, which cut off the title and the help text
    /// in a 720 px window. Confirm and Skip sit below the scrolling area, so they never scroll; a field that only fits
    /// scrolled stays in view.
    /// </summary>
    private void ShowFormTitle(Control focused)
    {
        if (ConfirmScroll.Content is not UIElement content || ConfirmScroll.VerticalOffset == 0) return;
        double bottom = focused.TransformToVisual(content).TransformPoint(new global::Windows.Foundation.Point(0, focused.ActualHeight)).Y;
        if (bottom <= ConfirmScroll.ViewportHeight) ConfirmScroll.ChangeView(null, 0, null, true);
    }

    /// <summary>
    /// Moves keyboard focus to the first of the candidates that is enabled, visible and takes focus. Every command
    /// button is disabled while busy, so WinUI moved focus to the first focusable control (Settings), and Enter then
    /// opened Settings. Callers name the next useful command for when the work is done.
    /// Waits for open dialogs and flyouts to close, because a closing dialog puts focus back where it was afterwards,
    /// and checks that focus holds on two checks 25 ms apart: a panel may only just have become visible, and WinUI
    /// may still move focus away from a button that was disabled while busy. Gives up after about a second. Once focus holds, calls <paramref name="focused"/> with the control.
    /// </summary>
    private async void FocusWhenReady(Func<Control[]> candidates, Action<Control>? focused = null)
    {
        int held = 0;
        Control? target = null;
        for (int attempt = 0; attempt < 40 && held < 2; attempt++)
        {
            await Task.Delay(25);
            if (busyNow || Root.XamlRoot is not { } root) return;
            // A tooltip is a popup too and can stay open for seconds; only a dialog or flyout is waited for.
            if (Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Any(p => p.Child is not ToolTip)) { held = 0; continue; }
            target = candidates().Where(c => c.IsEnabled && c.Visibility == Visibility.Visible).Select(Reachable).FirstOrDefault();
            if (target is null) return;
            if (ReferenceEquals(Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(root), target)) { held++; continue; }
            held = 0;
            Root.UpdateLayout();
            if (!target.Focus(FocusState.Keyboard))
            {
                // Not focusable (for example in the command bar's overflow menu): try the next candidate once.
                var rest = candidates().Select(Reachable).SkipWhile(c => !ReferenceEquals(c, target)).Skip(1)
                    .FirstOrDefault(c => c.IsEnabled && c.Visibility == Visibility.Visible && c.Focus(FocusState.Keyboard));
                if (rest is null) return;
                candidates = () => [rest];
            }
        }
        if (held >= 2 && target is not null) focused?.Invoke(target);
    }

    /// <summary>
    /// The control that takes keyboard focus for a command. In a narrow window a command bar button moves into the
    /// overflow menu, where it cannot take focus while the menu is closed; the More button that opens the menu stands
    /// in for it, so Enter leads to the next step instead of focus staying on an unrelated control.
    /// </summary>
    private Control Reachable(Control c) =>
        c is AppBarButton { IsInOverflow: true } && MoreButton() is { IsEnabled: true, Visibility: Visibility.Visible } more ? more : c;

    private Button? MoreButton() => Descendants(Commands).OfType<Button>().FirstOrDefault(b => b.Name == "MoreButton");

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var d in Descendants(child)) yield return d;
        }
    }

    private void ConfirmClicked(object sender, RoutedEventArgs e)
    {
        var row = current;
        if (row is null || !row.CanConfirm) return;
        string[] values = Boxes.Select(b => b.Text.Trim()).ToArray();
        var problems = InvoiceFiling.Validate(values[0], values[1], values[2], values[3], values[4]);
        if (problems.Count > 0)
        {
            Status.Text = L("StatusNotConfirmed", string.Join(" ", problems.Select(Review)));
            int bad = Array.FindIndex(FieldNames, f => problems[0].StartsWith(f + ":", StringComparison.Ordinal));
            Boxes[Math.Max(0, bad)].Focus(FocusState.Programmatic);
            return;
        }
        bool edited = FieldNames.Select(f => Prefilled(row.Document, f) ?? "").Where((p, i) => p != values[i]).Any();
        row.Confirmed = new(row.File, row.Document.Sha256!, values[0], values[1], values[2], values[3], values[4], edited);
        if (memory.Learn(row.Document.Review.SenderKeys, values[0]))
        {
            try { memory.Save(MemoryPath); }
            catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = L("StatusMemoryNotSaved", Review(ex.Message)); }
        }
        var next = rows.Skip(rows.IndexOf(row) + 1).Concat(rows).FirstOrDefault(r => r.CanConfirm && r.Confirmed is null);
        RefreshRows(next ?? row);
        int done = rows.Count(r => r.Confirmed is not null), open = rows.Count(r => r.CanConfirm && r.Confirmed is null);
        Status.Text = L(edited ? "StatusConfirmedEdited" : "StatusConfirmed", row.File, done, open) + (open == 0 ? " " + L("StatusAllConfirmed") : "");
        Busy(false);
        FocusForm();
    }

    private void SkipClicked(object sender, RoutedEventArgs e)
    {
        var row = current;
        if (row is null || !row.CanConfirm) return;
        bool withdrawn = row.Confirmed is not null;
        row.Confirmed = null;
        var next = rows.Skip(rows.IndexOf(row) + 1).Concat(rows).FirstOrDefault(r => r != row && r.CanConfirm && r.Confirmed is null);
        RefreshRows(next ?? row);
        Status.Text = L(withdrawn ? "StatusWithdrawn" : "StatusSkipped", row.File);
        Busy(false);
        FocusForm();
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
        int moved = 0;
        Busy(true);
        try
        {
            if (!SameFolder(batch.Root)) { Status.Text = L("StatusFolderChangedReview"); return; }
            var filing = await Task.Run(() => InvoiceFiling.Plan(batch.Root, toFile));
            var ready = filing.Moves.Items.Where(i => !i.Conflict).ToArray();
            var lines = ready.Take(8).Select(i => L("FilingRow", Path.GetFileName(i.Source), Path.GetRelativePath(batch.Root, i.Destination)))
                .Concat(filing.Problems.Take(8).Select(p => L("FilingHeldBack", p.Key, Review(p.Value))));
            var confirm = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, FlowDirection = Root.FlowDirection, Title = L(ready.Length == 1 ? "FileDialogTitleOne" : "FileDialogTitleOther", ready.Length),
                Content = new ScrollViewer
                {
                    MaxHeight = 360,
                    Content = new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap,
                        Text = L("FileDialogBody", InvoiceFiling.Folder) + "\n\n" + string.Join("\n", lines)
                    }
                },
                PrimaryButtonText = L("FileButton"), CloseButtonText = L("CancelButton"), DefaultButton = ContentDialogButton.Close
            };
            if (ready.Length == 0) { Status.Text = L("StatusNothingToFile", string.Join(" ", filing.Problems.Select(p => $"{p.Key}: {Review(p.Value)}"))); filingProblems = filing.Problems; return; }
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;
            Status.Text = L("StatusFiling");
            var results = await Task.Run(() => Journal().Apply(filing.Moves));
            foreach (var r in results.Where(r => r.Moved))
                if (rows.FirstOrDefault(x => x.File == r.File) is { } row) row.Filed = r.Message;
            filedResults = filedResults.Concat(results).ToArray();
            filingProblems = filing.Problems;
            RefreshRows(current);
            moved = results.Count(r => r.Moved);
            Status.Text = L(moved == 1 ? "StatusFiledOne" : "StatusFiledOther", moved, toFile.Length - moved);
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = L("StatusErrorReviewBatch", Review(ex.Message)); }
        finally
        {
            Busy(false);
            // After filing, the next step is the handoff; after a cancel, File invoices again. Save handoff can sit
            // in the command bar's overflow menu in a narrow window, so the others follow as fallbacks.
            FocusWhenReady(() => moved > 0 ? [Handoff, FileInvoices, Recovery] : [FileInvoices, Handoff, Recovery]);
        }
    }

    private async Task<string?> AskForCsv(string title, string body, string suggested)
    {
        var path = new TextBox { Header = L("CsvPathHeader"), Text = suggested };
        var confirm = new ContentDialog
        {
            XamlRoot = Root.XamlRoot, FlowDirection = Root.FlowDirection, Title = title,
            Content = new StackPanel { Spacing = 12, Children = { new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap }, path } },
            PrimaryButtonText = L("SaveCsvButton"), CloseButtonText = L("CancelButton"), DefaultButton = ContentDialogButton.Close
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
            string? destination = await AskForCsv(L("HandoffDialogTitle"), L("HandoffDialogBody"),
                Path.Combine(batch.Root, $"invoice-handoff-{DateTime.Now:yyyy-MM-dd-HHmmss}.csv"));
            if (destination is null) return;
            var results = filedResults;
            var problems = filingProblems;
            string saved = await Task.Run(() => InvoiceFiling.SaveHandoff(batch, confirmed, results, problems, destination));
            Status.Text = L("StatusHandoffSaved", batch.Documents.Count, confirmed.Length, rows.Count(r => r.Filed is not null), saved);
            StoreReview.HandoffSaved(this, IsIdle);
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = Review(ex.Message); }
        finally
        {
            Busy(false);
            // Saved or cancelled, focus returns to the button that was pressed. In a narrow window it sits in the
            // overflow menu, so the always-visible commands follow as fallbacks.
            FocusWhenReady(() => [Handoff, FileInvoices, Recovery, Folder]);
        }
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
                Status.Text = L("StatusFolderChangedScan");
                return;
            }
            string? destination = await AskForCsv(L("SnapshotDialogTitle"), L("SnapshotDialogBody"),
                Path.Combine(batch.Root, $"invoice-reconciliation-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv"));
            if (destination is null) return;
            string saved = await Task.Run(() => ReconciliationCsv.SaveNew(batch, destination));
            Status.Text = L("StatusSnapshotSaved", batch.Documents.Count, saved);
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = Review(ex.Message); }
        finally
        {
            Busy(false);
            // Back to the pressed button. If the folder changed, Export is disabled and the batch must be read again.
            FocusWhenReady(() => [Export, Invoices, Folder]);
        }
    }

    private async void MoveClicked(object sender, RoutedEventArgs e)
    {
        var snapshot = plan;
        if (snapshot is null) return;
        invoiceBatch = null;
        int moved = 0;
        Busy(true);
        try
        {
            if (!SameFolder(snapshot.Root)) { plan = null; Status.Text = L("StatusFolderChangedPreview"); return; }
            var confirm = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, FlowDirection = Root.FlowDirection, Title = L("MoveDialogTitle"),
                Content = L("MoveDialogBody", snapshot.Items.Count(x => !x.Conflict), snapshot.Root),
                PrimaryButtonText = L("MoveButton"), CloseButtonText = L("CancelButton"), DefaultButton = ContentDialogButton.Close
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;
            plan = null;
            Status.Text = L("StatusMoving");
            var outcomes = await Task.Run(() => Journal().Apply(snapshot));
            Results.ItemsSource = outcomes.Select(x => x.Moved ? L("MoveRowMoved", x.File, x.Message) : L("MoveRowSkipped", x.File, Review(x.Message))).ToArray();
            moved = outcomes.Count(x => x.Moved);
            Status.Text = L("StatusMoved", moved, outcomes.Count(x => !x.Moved));
        }
        catch (Exception ex) when (ExpectedFailure(ex))
        { plan = null; Status.Text = L("StatusErrorReviewBatch", Review(ex.Message)); }
        finally
        {
            Busy(false);
            // After a move the next useful command is Undo batches; after a cancel, Move again (still enabled).
            FocusWhenReady(() => moved > 0 ? [Recovery, Scan, Folder] : [Move, Scan, Folder]);
        }
    }

    private void ShowRecovery(RecoveryBatch report)
    {
        Results.ItemsSource = report.Entries.Select(x =>
            L("RecoveryRow", x.File, L("RecoveryState" + x.State), x.Destination, Review(x.Detail))).ToArray();
        Status.Text = L(report.Finished ? "StatusBatch" : "StatusInterruptedBatch", report.CanRestore, report.NeedsReview);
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
            { Results.ItemsSource = null; Status.Text = L("StatusNoBatch"); return; }
            ShowRecovery(report);
            if (report.CanRestore == 0 && report.Finished) return;
            var confirm = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, FlowDirection = Root.FlowDirection, Title = L(report.Finished ? "UndoDialogTitle" : "RecoverDialogTitle"),
                Content = L("UndoDialogBody", report.CanRestore, report.NeedsReview),
                PrimaryButtonText = L("RecoverButton"), CloseButtonText = L("CancelButton"), DefaultButton = ContentDialogButton.Close
            };
            if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;
            Status.Text = L("StatusRecovering");
            var recovered = await Task.Run(() => Journal().UndoBatch(path, report.Id));
            ShowRecovery(recovered);
        }
        catch (Exception ex) when (ExpectedFailure(ex)) { Status.Text = Review(ex.Message); }
        finally
        {
            Busy(false);
            FocusWhenReady(() => [Recovery, Folder]);
        }
    }
}
