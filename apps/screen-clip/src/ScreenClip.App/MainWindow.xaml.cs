using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using ScreenClip.Core;
using ScreenClip.Windows;
using Windows.ApplicationModel.DataTransfer;

namespace ScreenClip.App;

public sealed partial class MainWindow : Window
{
    private sealed class Step(string caption, byte[] bgra, int width, int height)
    {
        public string Caption { get; } = caption;
        public byte[] Bgra { get; } = bgra;
        public int Width { get; } = width;
        public int Height { get; } = height;
        public List<MaskRect> Masks { get; } = [];
        public int Number { get; set; }
        public override string ToString() => string.Create(CultureInfo.CurrentCulture,
            $"{Number}. {Caption.Split('\n')[0]} ({Width}×{Height}, {Masks.Count} mask{(Masks.Count == 1 ? "" : "s")})");
    }

    private readonly ObservableCollection<Step> steps = [];
    private string? preview;
    private global::Windows.Foundation.Point? dragStart;

    public MainWindow()
    {
        InitializeComponent();
        StepList.ItemsSource = steps;
        BundlePath.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "bug-capsule-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".zip");
        IncludeWindows.Content = "Include Windows version (" + WindowsVersion() + ")";
        LoadWindows();
    }

    private static string WindowsVersion() => "Windows " + Environment.OSVersion.Version.ToString(3);

    private void LoadWindows()
    {
        // Copied to an array here so this project generates the Native AOT list support for it.
        try { WindowList.ItemsSource = WindowCapture.List().ToArray(); }
        catch (InvalidOperationException ex) { Status.Text = ex.Message; }
    }

    private void RefreshClicked(object sender, RoutedEventArgs e) { LoadWindows(); Status.Text = "Window list refreshed."; }

    private async void CaptureClicked(object sender, RoutedEventArgs e)
    {
        if (WindowList.SelectedItem is not WindowInfo target) { Status.Text = "Choose the window to capture first."; return; }
        if (string.IsNullOrWhiteSpace(Caption.Text)) { Status.Text = "Describe what happens in this step before capturing it."; return; }
        if (steps.Count >= CapsuleBundle.MaxSteps) { Status.Text = $"A bundle holds at most {CapsuleBundle.MaxSteps} steps."; return; }
        if (!GraphicsCapture.IsAvailable) { Status.Text = "Window capture is not supported on this PC."; return; }
        CaptureButton.IsEnabled = false;
        try
        {
            var (bgra, width, height) = await GraphicsCapture.CaptureAsync(target.Handle, TimeSpan.FromSeconds(5));
            if (Frames.LooksBlank(bgra)) { Status.Text = "The captured picture is a single colour, so it was not added. The window may block capture."; return; }
            var step = new Step(Caption.Text.Trim(), bgra, width, height);
            steps.Add(step);
            Renumber();
            StepList.SelectedItem = step;
            Caption.Text = "";
            Status.Text = $"Step {steps.Count} captured from “{target.Title}”. Check it for private information and mask it.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.Runtime.InteropServices.COMException)
        { Status.Text = "Capture failed: " + ex.Message; }
        finally { CaptureButton.IsEnabled = true; }
    }

    private void Renumber()
    {
        for (int i = 0; i < steps.Count; i++) steps[i].Number = i + 1;
        var selected = StepList.SelectedItem;
        StepList.ItemsSource = null;
        StepList.ItemsSource = steps;
        StepList.SelectedItem = selected;
    }

    private Step? Selected => StepList.SelectedItem as Step;

    private void StepSelected(object sender, SelectionChangedEventArgs e)
    {
        bool any = Selected is not null;
        RemoveStep.IsEnabled = AddMask.IsEnabled = any;
        UndoMask.IsEnabled = any && Selected!.Masks.Count > 0;
        ShowPreview();
    }

    private void ShowPreview()
    {
        if (Selected is not { } step) { Preview.Source = null; return; }
        var pixels = Redaction.Apply(step.Bgra, step.Width, step.Height, step.Masks);
        var bitmap = new WriteableBitmap(step.Width, step.Height);
        using (var stream = bitmap.PixelBuffer.AsStream()) stream.Write(pixels);
        bitmap.Invalidate();
        Preview.Source = bitmap;
        Preview.MaxWidth = step.Width;
    }

    private void RemoveStepClicked(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } step) return;
        steps.Remove(step);
        Renumber();
        Status.Text = "Step removed.";
    }

    private void AddMaskToSelected(MaskRect mask)
    {
        if (Selected is not { } step) return;
        if (mask.Within(step.Width, step.Height) is null) { Status.Text = $"That mask is outside the {step.Width}×{step.Height} picture."; return; }
        step.Masks.Add(mask);
        UndoMask.IsEnabled = true;
        ShowPreview();
        Renumber();
        Status.Text = $"Mask {mask} added to step {step.Number}.";
    }

    private void AddMaskClicked(object sender, RoutedEventArgs e)
    {
        try { AddMaskToSelected(MaskRect.Parse(MaskText.Text)); MaskText.Text = ""; }
        catch (FormatException ex) { Status.Text = ex.Message; }
    }

    private void UndoMaskClicked(object sender, RoutedEventArgs e)
    {
        if (Selected is not { Masks.Count: > 0 } step) return;
        step.Masks.RemoveAt(step.Masks.Count - 1);
        UndoMask.IsEnabled = step.Masks.Count > 0;
        ShowPreview();
        Renumber();
        Status.Text = $"Last mask removed from step {step.Number}.";
    }

    private void PreviewPressed(object sender, PointerRoutedEventArgs e)
    {
        if (Selected is null || Preview.ActualWidth <= 0) return;
        dragStart = e.GetCurrentPoint(Preview).Position;
        PreviewHost.CapturePointer(e.Pointer);
        UpdateSelection(dragStart.Value);
        Selection.Visibility = Visibility.Visible;
    }

    private void PreviewMoved(object sender, PointerRoutedEventArgs e)
    {
        if (dragStart is not null) UpdateSelection(e.GetCurrentPoint(Preview).Position);
    }

    private void UpdateSelection(global::Windows.Foundation.Point end)
    {
        var start = dragStart!.Value;
        double x = Math.Clamp(Math.Min(start.X, end.X), 0, Preview.ActualWidth), y = Math.Clamp(Math.Min(start.Y, end.Y), 0, Preview.ActualHeight);
        double r = Math.Clamp(Math.Max(start.X, end.X), 0, Preview.ActualWidth), b = Math.Clamp(Math.Max(start.Y, end.Y), 0, Preview.ActualHeight);
        Canvas.SetLeft(Selection, x); Canvas.SetTop(Selection, y);
        Selection.Width = r - x; Selection.Height = b - y;
    }

    private void PreviewReleased(object sender, PointerRoutedEventArgs e)
    {
        if (dragStart is null || Selected is not { } step) return;
        PreviewHost.ReleasePointerCapture(e.Pointer);
        Selection.Visibility = Visibility.Collapsed;
        dragStart = null;
        // Convert from displayed size to picture pixels, rounding outward so the mask never covers less than was drawn.
        double scale = step.Width / Preview.ActualWidth;
        double left = Canvas.GetLeft(Selection), top = Canvas.GetTop(Selection);
        int x = (int)Math.Floor(left * scale), y = (int)Math.Floor(top * scale);
        int right = (int)Math.Ceiling((left + Selection.Width) * scale), bottom = (int)Math.Ceiling((top + Selection.Height) * scale);
        if (right - x < 2 || bottom - y < 2) return;
        AddMaskToSelected(new MaskRect(x, y, right - x, bottom - y));
    }

    private void PreviewCanceled(object sender, PointerRoutedEventArgs e)
    {
        dragStart = null;
        Selection.Visibility = Visibility.Collapsed;
    }

    private Report CurrentReport() => new(ReportTitle.Text, Steps.Text, Expected.Text, Actual.Text, EnvironmentText.Text);

    private CapsuleEnvironment CurrentEnvironment() => new(AppName.Text, AppVersion.Text, IncludeWindows.IsChecked == true ? WindowsVersion() : null);

    private static PrivacyTerms Privacy() => new([
        ("Windows user name", Environment.UserName),
        ("computer name", Environment.MachineName),
        ("profile folder", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
    ]);

    private async void ExportClicked(object sender, RoutedEventArgs e)
    {
        if (steps.Count == 0) { Status.Text = "Capture at least one step before exporting."; return; }
        string path = BundlePath.Text.Trim();
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || !Path.IsPathFullyQualified(path)) { Status.Text = "Enter a full path ending in .zip."; return; }
        if (File.Exists(path)) { Status.Text = "A file with that name already exists; choose another name."; return; }
        var report = CurrentReport();
        var environment = CurrentEnvironment();
        var frames = steps.Select(s => new CapsuleStep(s.Caption, s.Bgra, s.Width, s.Height, [.. s.Masks])).ToArray();
        ExportButton.IsEnabled = false;
        Status.Text = "Exporting and checking the bundle…";
        try
        {
            var problems = await Task.Run(() => CapsuleBundle.Write(path, report, frames, environment, Privacy()));
            Status.Text = problems.Count == 0
                ? $"Bundle saved and checked: {Plural(frames.Length, "step")}, {Plural(frames.Sum(f => f.Masks.Count), "masked region")}, no unmasked pixels under any mask. {path}"
                : "Not exported. " + string.Join(" ", problems);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        { Status.Text = "Not exported: " + ex.Message; }
        finally { ExportButton.IsEnabled = true; }
    }

    private static string Plural(int count, string noun) => string.Create(CultureInfo.CurrentCulture, $"{count} {noun}{(count == 1 ? "" : "s")}");

    private void Edited(object sender, TextChangedEventArgs e)
    {
        preview = null;
        if (Copy is not null) Copy.IsEnabled = false;
        if (Output is not null) Output.Text = "";
    }

    private void PreviewClicked(object sender, RoutedEventArgs e)
    {
        preview = null; Copy.IsEnabled = false; Output.Text = "";
        try
        {
            preview = BugReport.Markdown(CurrentReport());
            Output.Text = preview;
            Status.Text = "Review the report for private information before copying.";
            Copy.IsEnabled = true;
        }
        catch (ArgumentException ex) { Status.Text = ex.Message; }
    }

    private void CopyClicked(object sender, RoutedEventArgs e)
    {
        if (preview is null) return;
        try
        {
            var data = new DataPackage();
            data.SetText(preview);
            Clipboard.SetContent(data);
            Status.Text = "Report copied. Share only with the intended recipient.";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        { Status.Text = ex.Message; }
    }
}
