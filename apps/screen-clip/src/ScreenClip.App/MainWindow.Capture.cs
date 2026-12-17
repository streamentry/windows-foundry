using Microsoft.UI.Xaml;
using ScreenClip.Core;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace ScreenClip.App;

/// <summary>Capture one window, hide chosen areas with solid black, verify the decoded PNG, save an offline bundle.</summary>
public sealed partial class MainWindow
{
    private byte[]? captured;
    private int capturedWidth, capturedHeight;

    private void ListWindowsClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var targets = WindowCapture.List();
            WindowList.ItemsSource = targets;
            WindowList.SelectedIndex = targets.Count > 0 ? 0 : -1;
            Status.Text = $"{targets.Count} windows. Choose one, then Capture window.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { Status.Text = ex.Message; }
    }

    private void CaptureClicked(object sender, RoutedEventArgs e)
    {
        captured = null; SaveBundle.IsEnabled = false;
        if (WindowList.SelectedItem is not CaptureTarget target) { Status.Text = "Choose a window first (List windows)."; return; }
        try
        {
            (captured, capturedWidth, capturedHeight) = WindowCapture.Capture(target.Handle);
            SaveBundle.IsEnabled = true;
            ShowCapture();
            CaptureInfo.Text = $"Captured \"{target.Title}\": {capturedWidth}×{capturedHeight} pixels. Areas to hide use these pixels, from the top-left corner.";
            Status.Text = "Captured once. Nothing is recorded in the background. Add areas to hide, then save.";
        }
        catch (InvalidOperationException ex) { Status.Text = ex.Message; }
    }

    private async void SaveBundleClicked(object sender, RoutedEventArgs e)
    {
        if (captured is null) return;
        SaveBundle.IsEnabled = false;
        try
        {
            string markdown = BugReport.Markdown(new(ReportTitle.Text, Steps.Text, Expected.Text, Actual.Text, EnvironmentText.Text));
            var masks = Redaction.ParseMasks(Masks.Text, capturedWidth, capturedHeight);
            byte[] pixels = (byte[])captured.Clone();
            Redaction.Apply(pixels, capturedWidth, capturedHeight, masks);
            byte[] png = await EncodePng(pixels, capturedWidth, capturedHeight);
            // Check what will actually be shared: decode the PNG and confirm every hidden pixel is black.
            var (decoded, w, h) = await DecodePng(png);
            if (w != capturedWidth || h != capturedHeight) throw new InvalidOperationException("The saved image has a different size; nothing was saved.");
            int leaks = Redaction.Leaks(decoded, w, h, masks);
            if (leaks > 0) throw new InvalidOperationException($"{leaks} pixels in hidden areas were not black after saving; nothing was saved.");
            string folder = Folder.Text.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(folder) || !Directory.Exists(folder) || folder.StartsWith(@"\\", StringComparison.Ordinal))
                throw new ArgumentException("Enter the full path of an existing local folder for the bundle.");
            string path = Path.Combine(folder, "bug-report-" + Guid.NewGuid().ToString("N")[..8] + ".zip");
            await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                Bundle.Write(file, markdown, png);
            Status.Text = $"Saved {Path.GetFileName(path)}: report.md and a {w}×{h} screenshot with {masks.Count} hidden area(s), checked after encoding (0 pixels leaked).";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        { Status.Text = ex.Message; }
        finally { SaveBundle.IsEnabled = captured is not null; }
    }

    private static async Task<byte[]> EncodePng(byte[] pixels, int width, int height)
    {
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)width, (uint)height, 96, 96, pixels);
        await encoder.FlushAsync();
        byte[] bytes = new byte[stream.Size];
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync((uint)stream.Size);
        reader.ReadBytes(bytes);
        return bytes;
    }

    private static async Task<(byte[] Pixels, int Width, int Height)> DecodePng(byte[] png)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0))) { writer.WriteBytes(png); await writer.StoreAsync(); }
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, new BitmapTransform(),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        return (data.DetachPixelData(), (int)decoder.PixelWidth, (int)decoder.PixelHeight);
    }
}
