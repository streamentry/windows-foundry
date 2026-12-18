using FileOrganizer.Core;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace FileOrganizer.Windows;

/// <summary>
/// Local document text for PDFs and scanned images using only built-in Windows components:
/// Windows.Data.Pdf renders each page and Windows.Media.Ocr recognises it. Nothing leaves the machine
/// and no third-party parser is involved. Words are regrouped into visual rows by their vertical position,
/// so a label and its value in separate OCR lines on the same row are rejoined.
/// </summary>
public static class DocumentText
{
    public const int MaxPages = 5;
    private const double RenderDpi = 300;

    public static bool IsAvailable => OcrEngine.TryCreateFromUserProfileLanguages() is not null;

    public static bool Supports(string path) => Path.GetExtension(path).ToLowerInvariant() is ".pdf" or ".png" or ".jpg" or ".jpeg" or ".tif" or ".tiff" or ".bmp";

    /// <summary>
    /// Two independent OCR passes (PDF pages rendered at 300 and 200 dpi; images at full and 70% size). Measured on
    /// held-out fonts: single-pass character misreads ("INV-" as "NV-", "930.01" as "30.01") mostly differ between
    /// scales, so <see cref="InvoiceTextExtractor.Agree"/> proposes only values both passes read identically.
    /// </summary>
    public static (IReadOnlyList<TextRow> First, IReadOnlyList<TextRow> Second) ReadTwice(string path, CancellationToken token = default) =>
        (Read(path, token, 300, 1.0), Read(path, token, 200, 0.7));

    /// <summary>Reads up to <see cref="MaxPages"/> pages. Throws IOException for unreadable, encrypted or unsupported documents.</summary>
    public static IReadOnlyList<TextRow> Read(string path, CancellationToken token = default) => Read(path, token, RenderDpi, 1.0);

    private static IReadOnlyList<TextRow> Read(string path, CancellationToken token, double dpi, double imageScale)
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages() ?? throw new IOException("No Windows OCR language is installed.");
        try
        {
            var file = StorageFile.GetFileFromPathAsync(path).AsTask(token).GetAwaiter().GetResult();
            var rows = new List<TextRow>();
            if (Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                var pdf = PdfDocument.LoadFromFileAsync(file).AsTask(token).GetAwaiter().GetResult();
                if (pdf.IsPasswordProtected) throw new IOException("Password-protected PDF.");
                for (uint i = 0; i < Math.Min(pdf.PageCount, (uint)MaxPages); i++)
                {
                    token.ThrowIfCancellationRequested();
                    using var page = pdf.GetPage(i);
                    double scale = dpi / 96.0;
                    uint width = (uint)Math.Min(page.Size.Width * scale, OcrEngine.MaxImageDimension);
                    using var stream = new InMemoryRandomAccessStream();
                    page.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = width }).AsTask(token).GetAwaiter().GetResult();
                    rows.AddRange(Recognize(engine, stream, (int)i + 1, 1.0, token));
                }
            }
            else
            {
                using var stream = file.OpenReadAsync().AsTask(token).GetAwaiter().GetResult();
                rows.AddRange(Recognize(engine, stream, 1, imageScale, token));
            }
            return rows.AsReadOnly();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            throw new IOException("Could not read document text: " + ex.GetType().Name, ex);
        }
    }

    private static IEnumerable<TextRow> Recognize(OcrEngine engine, IRandomAccessStream stream, int page, double imageScale, CancellationToken token)
    {
        var decoder = BitmapDecoder.CreateAsync(stream).AsTask(token).GetAwaiter().GetResult();
        if (imageScale < 1.0 || decoder.PixelWidth > OcrEngine.MaxImageDimension || decoder.PixelHeight > OcrEngine.MaxImageDimension)
        {
            double s = Math.Min(imageScale, (double)OcrEngine.MaxImageDimension / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
            var transform = new BitmapTransform { ScaledWidth = (uint)(decoder.PixelWidth * s), ScaledHeight = (uint)(decoder.PixelHeight * s) };
            using var scaled = decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage).AsTask(token).GetAwaiter().GetResult();
            return Rows(engine.RecognizeAsync(scaled).AsTask(token).GetAwaiter().GetResult(), page);
        }
        using var bitmap = decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(token).GetAwaiter().GetResult();
        return Rows(engine.RecognizeAsync(bitmap).AsTask(token).GetAwaiter().GetResult(), page);
    }

    private sealed record Word(string Text, double X, double Top, double Bottom);

    /// <summary>Groups OCR words into visual rows by vertical overlap, left to right.</summary>
    public static IReadOnlyList<TextRow> Rows(OcrResult result, int page) =>
        Group(result.Lines.SelectMany(l => l.Words).Select(w => new Word(w.Text, w.BoundingRect.X, w.BoundingRect.Y, w.BoundingRect.Y + w.BoundingRect.Height)), page);

    private static IReadOnlyList<TextRow> Group(IEnumerable<Word> words, int page)
    {
        var rows = new List<List<Word>>();
        foreach (var w in words.OrderBy(w => (w.Top + w.Bottom) / 2))
        {
            double mid = (w.Top + w.Bottom) / 2;
            var row = rows.LastOrDefault();
            if (row is not null)
            {
                double top = row.Average(x => x.Top), bottom = row.Average(x => x.Bottom);
                if (mid > top && mid < bottom) { row.Add(w); continue; }
            }
            rows.Add([w]);
        }
        return rows.Select((r, i) => new TextRow(page, i + 1, string.Join(" ", r.OrderBy(w => w.X).Select(w => w.Text)))).ToArray();
    }
}
