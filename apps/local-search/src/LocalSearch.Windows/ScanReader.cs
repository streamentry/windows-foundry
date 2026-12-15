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
/// Every page is recognised, so scanned PDFs without a text layer are searchable too. Each page is read twice,
/// at two scales: OCR misreads mostly differ between scales, so lines the second pass reads differently are kept
/// as well (measured in PRODUCT.md).
/// </summary>
public static class ScanReader
{
    public const int MaxPages = 300;
    private const double RenderDpi = 300;
    private const double SecondDpi = 200;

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
                    pages.Add(Merge(RenderAndRecognize(engine, page, RenderDpi, token), RenderAndRecognize(engine, page, SecondDpi, token)));
                }
            }
            else
            {
                using var stream = file.OpenReadAsync().AsTask(token).GetAwaiter().GetResult();
                var first = Recognize(engine, stream, 1.0, token);
                stream.Seek(0);
                pages.Add(Merge(first, Recognize(engine, stream, SecondDpi / RenderDpi, token)));
            }
            return pages.AsReadOnly();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            throw new IOException("could not be read (" + ex.GetType().Name + ")", ex);
        }
    }

    /// <summary>The first pass's lines, then any second-pass line that differs from all of them.</summary>
    private static IReadOnlyList<string> Merge(IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        var seen = new HashSet<string>(first, StringComparer.Ordinal);
        return first.Concat(second.Where(seen.Add)).ToArray();
    }

    private static IReadOnlyList<string> RenderAndRecognize(OcrEngine engine, PdfPage page, double dpi, CancellationToken token)
    {
        uint width = (uint)Math.Min(page.Size.Width * dpi / 96.0, OcrEngine.MaxImageDimension);
        using var stream = new InMemoryRandomAccessStream();
        page.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = width }).AsTask(token).GetAwaiter().GetResult();
        return Recognize(engine, stream, 1.0, token);
    }

    private static IReadOnlyList<string> Recognize(OcrEngine engine, IRandomAccessStream stream, double scale, CancellationToken token)
    {
        var decoder = BitmapDecoder.CreateAsync(stream).AsTask(token).GetAwaiter().GetResult();
        uint max = OcrEngine.MaxImageDimension;
        SoftwareBitmap bitmap;
        if (scale < 1.0 || decoder.PixelWidth > max || decoder.PixelHeight > max)
        {
            double s = Math.Min(scale, (double)max / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
            var transform = new BitmapTransform { ScaledWidth = (uint)(decoder.PixelWidth * s), ScaledHeight = (uint)(decoder.PixelHeight * s) };
            bitmap = decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage).AsTask(token).GetAwaiter().GetResult();
        }
        else bitmap = decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(token).GetAwaiter().GetResult();
        using (bitmap)
            return engine.RecognizeAsync(bitmap).AsTask(token).GetAwaiter().GetResult().Lines.Select(l => l.Text).ToArray();
    }
}
