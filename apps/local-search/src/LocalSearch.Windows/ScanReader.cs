using LocalSearch.Core;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace LocalSearch.Windows;

/// <summary>
/// Reads PDF pages and images as text on this PC, using only components built into Windows:
/// Windows.Data.Pdf renders each page and Windows.Media.Ocr recognises it. Nothing is uploaded.
/// Every page is recognised, so scanned PDFs without a text layer are searchable too.
/// </summary>
public static class ScanReader
{
    public const int MaxPages = 300;
    private const double RenderDpi = 300;

    public static bool IsAvailable => OcrEngine.TryCreateFromUserProfileLanguages() is not null;

    public static IReadOnlyList<IReadOnlyList<string>> Read(string path, CancellationToken token)
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages() ?? throw new IOException("No Windows OCR language is installed.");
        try
        {
            var file = StorageFile.GetFileFromPathAsync(path).AsTask(token).GetAwaiter().GetResult();
            var pages = new List<IReadOnlyList<string>>();
            if (Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                var pdf = PdfDocument.LoadFromFileAsync(file).AsTask(token).GetAwaiter().GetResult();
                if (pdf.IsPasswordProtected) throw new IOException("password-protected PDF");
                if (pdf.PageCount > MaxPages) throw new IOException($"more than {MaxPages} pages");
                for (uint i = 0; i < pdf.PageCount; i++)
                {
                    token.ThrowIfCancellationRequested();
                    using var page = pdf.GetPage(i);
                    uint width = (uint)Math.Min(page.Size.Width * RenderDpi / 96.0, OcrEngine.MaxImageDimension);
                    using var stream = new InMemoryRandomAccessStream();
                    page.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = width }).AsTask(token).GetAwaiter().GetResult();
                    pages.Add(Recognize(engine, stream, token));
                }
            }
            else
            {
                using var stream = file.OpenReadAsync().AsTask(token).GetAwaiter().GetResult();
                pages.Add(Recognize(engine, stream, token));
            }
            return pages.AsReadOnly();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            throw new IOException("could not be read (" + ex.GetType().Name + ")", ex);
        }
    }

    private static IReadOnlyList<string> Recognize(OcrEngine engine, IRandomAccessStream stream, CancellationToken token)
    {
        var decoder = BitmapDecoder.CreateAsync(stream).AsTask(token).GetAwaiter().GetResult();
        uint max = OcrEngine.MaxImageDimension;
        SoftwareBitmap bitmap;
        if (decoder.PixelWidth > max || decoder.PixelHeight > max)
        {
            double s = (double)max / Math.Max(decoder.PixelWidth, decoder.PixelHeight);
            var transform = new BitmapTransform { ScaledWidth = (uint)(decoder.PixelWidth * s), ScaledHeight = (uint)(decoder.PixelHeight * s) };
            bitmap = decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage).AsTask(token).GetAwaiter().GetResult();
        }
        else bitmap = decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(token).GetAwaiter().GetResult();
        using (bitmap)
            return engine.RecognizeAsync(bitmap).AsTask(token).GetAwaiter().GetResult().Lines.Select(l => l.Text).ToArray();
    }
}
