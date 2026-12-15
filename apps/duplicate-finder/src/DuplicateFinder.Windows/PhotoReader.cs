using DuplicateFinder.Core;
using Windows.Graphics.Imaging;
using Windows.Storage;

namespace DuplicateFinder.Windows;

/// <summary>
/// Decodes a photo with the Windows Imaging Component (built into Windows; HEIC needs the system's HEIF codec)
/// into a small grayscale image and returns its <see cref="VisualSignature"/>. Read-only; nothing leaves the PC.
/// </summary>
public static class PhotoReader
{
    private const uint Target = 128;

    public static VisualSignature Signature(string path, CancellationToken token = default)
    {
        try
        {
            var file = StorageFile.GetFileFromPathAsync(path).AsTask(token).GetAwaiter().GetResult();
            using var stream = file.OpenReadAsync().AsTask(token).GetAwaiter().GetResult();
            var decoder = BitmapDecoder.CreateAsync(stream).AsTask(token).GetAwaiter().GetResult();
            uint w = decoder.OrientedPixelWidth, h = decoder.OrientedPixelHeight;
            double scale = Math.Min(1.0, (double)Target / Math.Min(w, h));
            var transform = new BitmapTransform
            {
                ScaledWidth = Math.Max(1, (uint)(decoder.PixelWidth * scale)),
                ScaledHeight = Math.Max(1, (uint)(decoder.PixelHeight * scale)),
                InterpolationMode = BitmapInterpolationMode.Fant,
            };
            var data = decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, transform,
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage).AsTask(token).GetAwaiter().GetResult().DetachPixelData();
            bool rotated = decoder.OrientedPixelWidth != decoder.PixelWidth;
            int width = (int)(rotated ? transform.ScaledHeight : transform.ScaledWidth), height = (int)(rotated ? transform.ScaledWidth : transform.ScaledHeight);
            var gray = new byte[width * height];
            for (int i = 0; i < gray.Length; i++)
                gray[i] = (byte)((data[i * 4 + 2] * 299 + data[i * 4 + 1] * 587 + data[i * 4] * 114) / 1000);
            return VisualSignature.FromGray(gray, width, height);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            throw new IOException("Could not decode the image (" + ex.GetType().Name + ").", ex);
        }
    }
}
