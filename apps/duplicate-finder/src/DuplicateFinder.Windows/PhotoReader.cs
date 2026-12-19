using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using DuplicateFinder.Core;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace DuplicateFinder.Windows;

/// <summary>
/// Reads capture metadata and a small picture signature with the Windows imaging codecs. Files are opened for reading
/// with shared access and never changed. Formats without an installed codec (often RAW) are still compared by bytes.
/// </summary>
public static class PhotoReader
{
    private static readonly string[] TimeQueries = ["/app1/ifd/exif/{ushort=36867}", "/ifd/exif/{ushort=36867}", "/app1/ifd/{ushort=306}", "/ifd/{ushort=306}"];
    private static readonly string[] SubSecQueries = ["/app1/ifd/exif/{ushort=37521}", "/ifd/exif/{ushort=37521}"];

    public static async Task<PhotoFacts> ReadAsync(string path, CancellationToken token)
    {
        long length;
        byte[] bytes;
        try
        {
            length = new FileInfo(path).Length;
            // Decoding needs the start of the file at most for metadata and a scaled thumbnail; read it whole but bounded.
            if (length > 512L * 1024 * 1024) return new(path, length, ReadNote: "larger than 512 MB; compared by bytes only");
            bytes = await File.ReadAllBytesAsync(path, token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return PhotoFacts.CannotRead(path, ex.Message);
        }
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer()).AsTask(token).ConfigureAwait(false);
            stream.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token).ConfigureAwait(false);
            var frame = await decoder.GetFrameAsync(0).AsTask(token).ConfigureAwait(false);
            string? time = await Query(frame, TimeQueries).ConfigureAwait(false);
            string? sub = await Query(frame, SubSecQueries).ConfigureAwait(false);
            string? camera = null;
            try
            {
                var props = await frame.BitmapProperties.GetPropertiesAsync(["System.Photo.CameraManufacturer", "System.Photo.CameraModel"]).AsTask(token).ConfigureAwait(false);
                camera = string.Join(' ', props.Values.Select(v => v.Value?.ToString()?.Trim()).Where(v => !string.IsNullOrEmpty(v)));
                if (camera.Length == 0) camera = null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { /* no camera tags */ }

            // Scaling applies to the stored pixels and the EXIF rotation after it: for a 90° rotation, ask for 8×9 so the
            // oriented result is 9×8. (Reading an 8×9 result as 9×8 made a tagged photo miss its rotated re-save.)
            bool rotated = frame.OrientedPixelWidth != frame.PixelWidth;
            var transform = new BitmapTransform { ScaledWidth = rotated ? 8u : 9u, ScaledHeight = rotated ? 9u : 8u, InterpolationMode = BitmapInterpolationMode.Fant };
            var data = await frame.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb).AsTask(token).ConfigureAwait(false);
            var bgra = data.DetachPixelData();
            var grey = new byte[72];
            for (int i = 0; i < 72; i++) grey[i] = (byte)((bgra[i * 4 + 2] * 299 + bgra[i * 4 + 1] * 587 + bgra[i * 4] * 114) / 1000);
            var visual = await Visual(frame, token).ConfigureAwait(false);
            return new(path, length, time?.Trim(), sub?.Trim(), camera, (int)frame.OrientedPixelWidth, (int)frame.OrientedPixelHeight, PhotoReview.Signature(grey), Visual: visual);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new(path, length, ReadNote: string.IsNullOrWhiteSpace(ex.Message) ? $"not decoded (0x{ex.HResult:X8})" : "not decoded: " + ex.Message.Trim());
        }
    }

    /// <summary>A grey view with a short side of at most 128 pixels, for <see cref="VisualSignature"/>. Null if too small.</summary>
    private static async Task<VisualSignature?> Visual(BitmapFrame frame, CancellationToken token)
    {
        const double Target = 128;
        if (frame.PixelWidth < VisualSignature.Grid || frame.PixelHeight < VisualSignature.Grid) return null;
        double scale = Math.Min(1.0, Target / Math.Min(frame.PixelWidth, frame.PixelHeight));
        var transform = new BitmapTransform
        {
            ScaledWidth = Math.Max(1, (uint)(frame.PixelWidth * scale)),
            ScaledHeight = Math.Max(1, (uint)(frame.PixelHeight * scale)),
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        var data = await frame.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb).AsTask(token).ConfigureAwait(false);
        var bgra = data.DetachPixelData();
        bool rotated = frame.OrientedPixelWidth != frame.PixelWidth;
        int width = (int)(rotated ? transform.ScaledHeight : transform.ScaledWidth), height = (int)(rotated ? transform.ScaledWidth : transform.ScaledHeight);
        if (width < VisualSignature.Grid || height < VisualSignature.Grid || bgra.Length < width * height * 4) return null;
        var grey = new byte[width * height];
        for (int i = 0; i < grey.Length; i++) grey[i] = (byte)((bgra[i * 4 + 2] * 299 + bgra[i * 4 + 1] * 587 + bgra[i * 4] * 114) / 1000);
        return VisualSignature.FromGray(grey, width, height);
    }

    private static async Task<string?> Query(BitmapFrame frame, string[] queries)
    {
        foreach (string query in queries)
        {
            try
            {
                var found = await frame.BitmapProperties.GetPropertiesAsync([query]);
                if (found.TryGetValue(query, out var value) && value.Value is { } v)
                {
                    string text = Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim('\0', ' ') ?? "";
                    if (text.Length > 0) return text;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { /* query not supported by this format */ }
        }
        return null;
    }
}
