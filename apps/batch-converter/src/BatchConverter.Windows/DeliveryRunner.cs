using System.Runtime.InteropServices;
using System.Security.Cryptography;
using BatchConverter.Core;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace BatchConverter.Windows;

/// <summary>
/// Converts one image to a contract-compliant JPEG using only built-in Windows imaging. Every output is checked by the
/// independent <see cref="JpegInspector"/> before it is written and again after it is read back from disk.
/// </summary>
public static class DeliveryRunner
{
    public static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".gif", ".webp", ".heic", ".jxr"];
    public const long MaxSourceBytes = 100_000_000;
    public const ulong MaxSourcePixels = 60_000_000;
    private const double QualityCeiling = 0.98;
    private const double ReductionStep = 0.85;

    public static bool Supports(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static async Task<DeliveryRow> ConvertAsync(string source, string outputFolder, int index, DeliveryContract contract, CancellationToken token)
    {
        contract.Validate();
        string name = Path.GetFileName(source);
        var info = new FileInfo(source);
        if ((info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0)
            return DeliveryRow.Failed(index, name, null, "SKIPPED", "Linked, hidden or system file.");
        if (info.Length > MaxSourceBytes) return DeliveryRow.Failed(index, name, null, "SKIPPED", "Source file is larger than 100 MB.");

        byte[] original;
        using (var read = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            original = new byte[read.Length];
            read.ReadExactly(original);
        }
        string sourceHash = Convert.ToHexString(SHA256.HashData(original));
        // Windows imaging decodes a truncated JPEG without an error and fills the missing rows, so a damaged photo would
        // otherwise be delivered as compliant. JPEG contents (whatever the file name) are checked structurally first.
        if (original.Length > 1 && original[0] == 0xFF && original[1] == 0xD8 && SourceJpegProblem(original) is { } damaged)
            return DeliveryRow.Failed(index, name, sourceHash, "FAIL", $"Source JPEG is damaged or incomplete ({damaged}). No output written.");
        try
        {
            var (pixels, width, height) = await DecodeAsync(original, token);
            var plan = contract.Plan((uint)width, (uint)height);
            if (plan.Infeasible is { } why) return DeliveryRow.Failed(index, name, sourceHash, "INFEASIBLE", why);
            // Largest content size (never below the contract's minimum) whose JPEG fits at or above the quality floor.
            byte[]? bytes = null;
            double quality = 0;
            long smallest = 0;
            DeliveryPlan used = plan;
            for (double scale = 1; bytes is null; scale *= ReductionStep)
            {
                token.ThrowIfCancellationRequested();
                if (contract.Reduce(plan, scale) is not { } step) break;
                used = step;
                var content = Pixels.Downscale(pixels, width, height, (int)step.ContentWidth, (int)step.ContentHeight);
                var canvas = Pixels.Compose(content, (int)step.ContentWidth, (int)step.ContentHeight, (int)step.CanvasWidth, (int)step.CanvasHeight,
                    (int)step.OffsetX, (int)step.OffsetY, contract.BackgroundRgb);
                (bytes, quality, smallest) = await SearchQualityAsync(canvas, step.CanvasWidth, step.CanvasHeight, contract, token);
            }
            if (bytes is null)
                return DeliveryRow.Failed(index, name, sourceHash, "FAIL",
                    $"Even at {Math.Max(used.ContentWidth, used.ContentHeight)} px (the smallest the contract allows) and quality {contract.QualityFloor:0.00}, the JPEG is {smallest:N0} bytes, above the {contract.MaxBytes:N0}-byte limit. No output written.");
            var violations = contract.Check(JpegInspector.Inspect(bytes), bytes.Length);
            if (violations.Count > 0) return DeliveryRow.Failed(index, name, sourceHash, "FAIL", [.. violations.Prepend("Encoded output failed verification; not written.")]);

            token.ThrowIfCancellationRequested();
            string outName = DeliveryNames.Resolve(contract.NamePattern, source, index);
            string target = Path.Combine(outputFolder, outName);
            try
            {
                using var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stream.Write(bytes);
                stream.Flush(true);
            }
            catch (IOException) when (File.Exists(target))
            {
                return DeliveryRow.Failed(index, name, sourceHash, "FAIL", $"Output name '{outName}' is already used in this delivery; change the name pattern.");
            }

            // Verify what is actually on disk, not what was in memory.
            byte[] written = File.ReadAllBytes(target);
            var onDisk = JpegInspector.Inspect(written);
            var diskViolations = contract.Check(onDisk, written.Length);
            if (diskViolations.Count > 0 || !written.AsSpan().SequenceEqual(bytes))
            {
                File.Delete(target);
                return DeliveryRow.Failed(index, name, sourceHash, "FAIL", [.. diskViolations.Prepend("Written file failed verification and was removed.")]);
            }
            string[] notes = used.ContentWidth != plan.ContentWidth
                ? [$"Content reduced from {plan.ContentWidth}×{plan.ContentHeight} to {used.ContentWidth}×{used.ContentHeight} to meet the byte limit at quality ≥ {contract.QualityFloor:0.00}."]
                : [];
            return new(index, name, sourceHash, "PASS", outName, Convert.ToHexString(SHA256.HashData(written)), onDisk.Width, onDisk.Height, written.Length, quality,
                notes, (int)used.ContentWidth, (int)used.ContentHeight);
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return DeliveryRow.Failed(index, name, sourceHash, "FAIL", "Could not read or convert the image: " + ex.Message);
        }
    }

    /// <summary>Null when the source JPEG is structurally complete (frame, scan data and end marker), else the reason.</summary>
    internal static string? SourceJpegProblem(byte[] data)
    {
        var info = JpegInspector.Inspect(data);
        return info.Error ?? (info.HasEndMarker ? null : "no end-of-image marker");
    }

    /// <summary>Decodes to premultiplied BGRA in display orientation (EXIF applied) and sRGB.</summary>
    internal static async Task<(byte[] Pixels, int Width, int Height)> DecodeAsync(byte[] data, CancellationToken token)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(data);
            await writer.StoreAsync().AsTask(token);
            await writer.FlushAsync().AsTask(token);
            writer.DetachStream();
        }
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token);
        if ((ulong)decoder.PixelWidth * decoder.PixelHeight > MaxSourcePixels) throw new InvalidDataException("Image exceeds 60 megapixels.");
        var data2 = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform(),
            ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb).AsTask(token);
        byte[] pixels = data2.DetachPixelData();
        int w = (int)decoder.OrientedPixelWidth, h = (int)decoder.OrientedPixelHeight;
        if (pixels.Length != w * h * 4) throw new InvalidDataException("Decoder returned an unexpected pixel buffer size.");
        return (pixels, w, h);
    }

    internal static async Task<byte[]> EncodeAsync(byte[] canvas, uint width, uint height, double quality, CancellationToken token)
    {
        using var memory = new InMemoryRandomAccessStream();
        var settings = new BitmapPropertySet { { "ImageQuality", new BitmapTypedValue((float)quality, global::Windows.Foundation.PropertyType.Single) } };
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, memory, settings).AsTask(token);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, width, height, 72, 72, canvas);
        await encoder.FlushAsync().AsTask(token);
        var result = new byte[memory.Size];
        using var reader = new DataReader(memory.GetInputStreamAt(0));
        await reader.LoadAsync((uint)memory.Size).AsTask(token);
        reader.ReadBytes(result);
        return result;
    }

    /// <summary>Highest measured quality whose output fits the byte limit. Only measured candidates are accepted, so a
    /// non-monotonic encoder can cost quality but never compliance.</summary>
    private static async Task<(byte[]? Bytes, double Quality, long Smallest)> SearchQualityAsync(byte[] canvas, uint w, uint h, DeliveryContract c, CancellationToken token)
    {
        var top = await EncodeAsync(canvas, w, h, QualityCeiling, token);
        if (top.Length <= c.MaxBytes) return (top, QualityCeiling, top.Length);
        var floor = await EncodeAsync(canvas, w, h, c.QualityFloor, token);
        if (floor.Length > c.MaxBytes) return (null, c.QualityFloor, floor.Length);
        double lo = c.QualityFloor, hi = QualityCeiling;
        byte[] best = floor;
        for (int i = 0; i < 6 && hi - lo > 0.01; i++)
        {
            token.ThrowIfCancellationRequested();
            double mid = Math.Round((lo + hi) / 2, 3);
            var candidate = await EncodeAsync(canvas, w, h, mid, token);
            if (candidate.Length <= c.MaxBytes) { best = candidate; lo = mid; }
            else hi = mid;
        }
        return (best, lo, best.Length);
    }
}
