using BatchConverter.Core;
using Microsoft.UI.Xaml;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace BatchConverter.App;

public sealed partial class MainWindow : Window
{
    private CancellationTokenSource? operation;
    public MainWindow()
    {
        InitializeComponent();
        Closed += (_, _) => operation?.Cancel();
    }
    private void CancelClicked(object sender, RoutedEventArgs e) => operation?.Cancel();

    private static async Task<string> ConvertOne(string source, string output, DeliveryContract contract, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var info = new FileInfo(source);
        if ((info.Attributes & (System.IO.FileAttributes.ReparsePoint | System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System)) != 0 || info.Length > 40_000_000)
            return "Skipped: linked, hidden, system or oversized file.";
        byte[] original = await File.ReadAllBytesAsync(source, token);
        bool jpegBytes = original.Length > 1 && original[0] == 0xFF && original[1] == 0xD8;
        if (jpegBytes && JpegCheck.Problem(original) is { } problem) return $"FAIL — {problem}. No output written.";
        var file = await StorageFile.GetFileFromPathAsync(source);
        using var input = await file.OpenReadAsync();
        var decoder = await BitmapDecoder.CreateAsync(input);
        bool png = decoder.DecoderInformation.CodecId == BitmapDecoder.PngDecoderId;
        if (decoder.DecoderInformation.CodecId != BitmapDecoder.JpegDecoderId && !png)
            return "Skipped: not a JPEG or PNG image.";
        ulong pixels = (ulong)decoder.PixelWidth * decoder.PixelHeight;
        if (pixels > DeliveryContract.MaxSourcePixels)
            return $"Skipped: {decoder.PixelWidth}×{decoder.PixelHeight} is over the {DeliveryContract.MaxSourcePixels / 1_000_000}-megapixel limit.";
        var size = contract.Fit(decoder.OrientedPixelWidth, decoder.OrientedPixelHeight);
        // Large photos are scaled while decoding so memory stays bounded. The decode transform works on stored pixels,
        // before EXIF rotation, so a 90°-rotated photo gets its width and height swapped here; the result is checked below.
        var decodeTransform = new BitmapTransform();
        bool scaledOnDecode = pixels > DeliveryContract.FullDecodePixels;
        if (scaledOnDecode)
        {
            bool swapped = decoder.OrientedPixelWidth != decoder.PixelWidth;
            decodeTransform.ScaledWidth = swapped ? size.Height : size.Width;
            decodeTransform.ScaledHeight = swapped ? size.Width : size.Height;
            decodeTransform.InterpolationMode = BitmapInterpolationMode.Fant;
        }
        // PNG contents (often saved with a .jpg name) are delivered as a real JPEG, unless they use transparency:
        // JPEG has none, and choosing a background colour is the user's decision.
        using var decoded = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, png ? BitmapAlphaMode.Straight : BitmapAlphaMode.Ignore,
            decodeTransform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
        if (png)
        {
            var pixelBuffer = new Windows.Storage.Streams.Buffer(checked((uint)(decoded.PixelWidth * decoded.PixelHeight * 4)));
            decoded.CopyToBuffer(pixelBuffer);
            byte[] pixelBytes = new byte[pixelBuffer.Length];
            using (var pixelReader = DataReader.FromBuffer(pixelBuffer)) pixelReader.ReadBytes(pixelBytes);
            if (PixelCheck.HasTransparency(pixelBytes))
                return "Skipped: PNG with transparency; JPEG cannot keep it, so choose a background colour first. No output written.";
        }
        using var bitmap = png ? SoftwareBitmap.Convert(decoded, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore) : SoftwareBitmap.Copy(decoded);
        if (scaledOnDecode && ((uint)bitmap.PixelWidth != size.Width || (uint)bitmap.PixelHeight != size.Height))
            return $"FAIL — large photo decoded as {bitmap.PixelWidth}×{bitmap.PixelHeight}, expected {size.Width}×{size.Height}. No output written.";
        foreach (float quality in DeliveryContract.QualitySteps)
        {
            token.ThrowIfCancellationRequested();
            using var memory = new InMemoryRandomAccessStream();
            var settings = new BitmapPropertySet { { "ImageQuality", new BitmapTypedValue(quality, Windows.Foundation.PropertyType.Single) } };
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, memory, settings);
            encoder.SetSoftwareBitmap(bitmap);
            if (!scaledOnDecode)
            {
                encoder.BitmapTransform.ScaledWidth = size.Width;
                encoder.BitmapTransform.ScaledHeight = size.Height;
                encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
            }
            await encoder.FlushAsync();
            token.ThrowIfCancellationRequested();
            if (memory.Size > (ulong)contract.MaxBytes) continue;
            memory.Seek(0);
            var verify = await BitmapDecoder.CreateAsync(memory);
            if (!contract.Pass(verify.OrientedPixelWidth, verify.OrientedPixelHeight, memory.Size))
                continue;
            memory.Seek(0);
            using var reader = new DataReader(memory.GetInputStreamAt(0));
            uint expected = checked((uint)memory.Size);
            if (await reader.LoadAsync(expected) != expected) throw new IOException("Incomplete encoded output.");
            byte[] bytes = new byte[expected];
            reader.ReadBytes(bytes);
            token.ThrowIfCancellationRequested();
            string target = Path.Combine(output, Path.GetFileName(source));
            bool created = false;
            try
            {
                using var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                created = true;
                stream.Write(bytes);
                stream.Flush(true);
            }
            catch
            {
                if (created) try { File.Delete(target); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                throw;
            }
            string pass = $"PASS — {verify.OrientedPixelWidth}×{verify.OrientedPixelHeight}, {bytes.Length:N0} bytes, quality {quality:F2}";
            if (png) pass += " (PNG contents, delivered as a real JPEG)";
            return DeliveryContract.IsLowQuality(quality)
                ? pass + " (low quality: check it before you upload)"
                : pass;
        }
        // Say what would work instead of only "too big": the largest smaller size that fits at the quality floor.
        foreach (double factor in new[] { .9, .8, .7, .6, .5, .4, .3 })
        {
            token.ThrowIfCancellationRequested();
            var smaller = DeliveryContract.Scale(size, factor);
            using var trial = new InMemoryRandomAccessStream();
            var floor = new BitmapPropertySet { { "ImageQuality", new BitmapTypedValue(DeliveryContract.QualitySteps[^1], Windows.Foundation.PropertyType.Single) } };
            var probe = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, trial, floor);
            probe.SetSoftwareBitmap(bitmap);
            probe.BitmapTransform.ScaledWidth = smaller.Width;
            probe.BitmapTransform.ScaledHeight = smaller.Height;
            probe.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
            await probe.FlushAsync();
            if (trial.Size <= (ulong)contract.MaxBytes)
                return $"FAIL — over {contract.MaxBytes / 1000:N0} KB even at quality {DeliveryContract.QualitySteps[^1]:F2} at {size.Width}×{size.Height}; it would fit at about {smaller.Width}×{smaller.Height}. No output written.";
        }
        return $"FAIL — over {contract.MaxBytes / 1000:N0} KB even at quality {DeliveryContract.QualitySteps[^1]:F2}, down to 30% of {size.Width}×{size.Height}. No output written.";
    }

    private async void RunClicked(object sender, RoutedEventArgs e)
    {
        if (operation is not null) return;
        using var cts = new CancellationTokenSource();
        operation = cts;
        Run.IsEnabled = false; Cancel.IsEnabled = true;
        Output.Text = ""; Status.Text = "Preparing batch...";
        var lines = new List<string>();
        string? output = null;
        try
        {
            if (!int.TryParse(Width.Text, out int width) || !int.TryParse(Height.Text, out int height) ||
                !long.TryParse(Kilobytes.Text, out long kb) || kb is < 1 or > 50000)
                throw new ArgumentException("Enter valid whole-number constraints.");
            var contract = new DeliveryContract(width, height, kb * 1000);
            contract.Validate();
            string source = DeliveryPaths.LocalFolder(Source.Text.Trim());
            string parent = Destination.Text.Trim();
            var files = Directory.EnumerateFiles(source)
                .Where(p => Path.GetExtension(p).Equals(".jpg", StringComparison.OrdinalIgnoreCase) || Path.GetExtension(p).Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                .Take(251).ToArray();
            if (files.Length == 0) throw new ArgumentException("No JPEG files found in the top-level source folder.");
            if (files.Length > 250) throw new ArgumentException("Choose at most 250 JPEGs per batch.");
            output = DeliveryPaths.CreateOutput(source, parent);
            lines.Add("Output: " + output);
            foreach (string file in files)
            {
                cts.Token.ThrowIfCancellationRequested();
                string outcome;
                try { outcome = await ConvertOne(file, output, contract, cts.Token); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException)
                { outcome = "FAIL — " + ex.Message; }
                lines.Add(Path.GetFileName(file) + " | " + outcome);
                Output.Text = string.Join(Environment.NewLine, lines);
            }
            Status.Text = "Batch finished. Inspect results and output folder; failed items were not accepted.";
        }
        catch (OperationCanceledException) { Status.Text = "Cancelled. Already completed output files remain."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Runtime.InteropServices.COMException)
        { Status.Text = ex.Message; }
        finally
        {
            Output.Text = string.Join(Environment.NewLine, lines);
            operation = null; Run.IsEnabled = true; Cancel.IsEnabled = false;
        }
    }
}
