using System.Runtime.InteropServices.WindowsRuntime;
using System.Security.Cryptography;
using LocalSearch.Core;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace LocalSearch.Windows;

/// <summary>
/// Reads scanned documents with the OCR built into Windows, page by page, keeping each word's box. The file is read
/// into memory once (shared read), hashed, and OCR runs on that copy, so the hash always describes the text found.
/// </summary>
public sealed class ScannedReader
{
    /// <summary>Resolution pages are read at. 250 dpi keeps small print legible without exceeding OCR size limits.</summary>
    public const double Dpi = 250;
    private readonly OcrEngine engine;
    private readonly OcrCache? cache;

    public ScannedReader(OcrCache? cache = null)
    {
        engine = OcrEngine.TryCreateFromUserProfileLanguages()
            ?? throw new InvalidOperationException("No Windows OCR language is installed. Add a language with OCR support in Windows Settings.");
        this.cache = cache;
    }

    public string EngineKey => "winocr-" + engine.RecognizerLanguage.LanguageTag;

    public async Task<DocumentResult> ReadAsync(string path, CancellationToken token)
    {
        byte[] bytes;
        try { bytes = await File.ReadAllBytesAsync(path, token).ConfigureAwait(false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { return new(new(path, null, null, [], "could not be opened: " + ex.Message), []); }
        string sha = Convert.ToHexStringLower(SHA256.HashData(bytes));

        if (cache?.Load(sha, EngineKey) is { } cached)
            return new(new(path, sha, cached.Count, [.. cached.Select(p => new PageStatus(p.Page, p.Lines.Count == 0 ? PageState.NoText : PageState.Read))], FromCache: true), cached);

        var pages = new List<PageText>();
        var statuses = new List<PageStatus>();
        int count;
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer()).AsTask(token).ConfigureAwait(false);
            stream.Seek(0);
            if (Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                PdfDocument pdf;
                try { pdf = await PdfDocument.LoadFromStreamAsync(stream).AsTask(token).ConfigureAwait(false); }
                catch (Exception ex) when (ex.HResult == unchecked((int)0x8007052B)) { return new(new(path, sha, null, [], "password-protected PDF"), []); }
                count = (int)pdf.PageCount;
                for (uint i = 0; i < pdf.PageCount; i++)
                {
                    token.ThrowIfCancellationRequested();
                    await ReadPage((int)i + 1, async () =>
                    {
                        using var page = pdf.GetPage(i);
                        return await RenderPdfPage(page, token).ConfigureAwait(false);
                    }, pages, statuses).ConfigureAwait(false);
                }
            }
            else
            {
                var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token).ConfigureAwait(false);
                count = (int)decoder.FrameCount;
                for (uint i = 0; i < decoder.FrameCount; i++)
                {
                    token.ThrowIfCancellationRequested();
                    await ReadPage((int)i + 1, async () => await DecodeFrame(await decoder.GetFrameAsync(i).AsTask(token).ConfigureAwait(false), token).ConfigureAwait(false), pages, statuses).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new(new(path, sha, null, [], "not a readable document (" + Describe(ex) + ")"), []);
        }

        var coverage = new FileCoverage(path, sha, count, statuses);
        if (cache is not null && statuses.All(s => s.State != PageState.Failed))
        {
            try { cache.Save(sha, EngineKey, pages); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* searching still works without the cache */ }
        }
        return new(coverage, pages);
    }

    private async Task ReadPage(int number, Func<Task<SoftwareBitmap>> render, List<PageText> pages, List<PageStatus> statuses)
    {
        try
        {
            using var bitmap = await render().ConfigureAwait(false);
            var result = await engine.RecognizeAsync(bitmap);
            var lines = result.Lines.Select(l => new Core.OcrLine([.. l.Words.Select(w => new Core.OcrWord(w.Text, w.BoundingRect.X, w.BoundingRect.Y, w.BoundingRect.Width, w.BoundingRect.Height))]))
                .Where(l => l.Words.Count > 0).ToArray();
            pages.Add(new(number, bitmap.PixelWidth, bitmap.PixelHeight, lines));
            statuses.Add(new(number, lines.Length == 0 ? PageState.NoText : PageState.Read));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            statuses.Add(new(number, PageState.Failed, Describe(ex)));
        }
    }

    /// <summary>Windows imaging errors often have no message; fall back to the error code so the gap is still explained.</summary>
    private static string Describe(Exception ex) => string.IsNullOrWhiteSpace(ex.Message) ? $"error 0x{ex.HResult:X8}" : ex.Message.Trim();

    private static uint Limit(double value) => (uint)Math.Clamp(Math.Round(value), 1, OcrEngine.MaxImageDimension);

    private static async Task<SoftwareBitmap> RenderPdfPage(PdfPage page, CancellationToken token)
    {
        // PdfPage.Size is in DIPs (1/96 inch).
        double scale = Math.Min(Dpi / 96, OcrEngine.MaxImageDimension / Math.Max(page.Size.Width, page.Size.Height));
        using var output = new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(output, new PdfPageRenderOptions
        {
            DestinationWidth = Limit(page.Size.Width * scale),
            DestinationHeight = Limit(page.Size.Height * scale),
            BackgroundColor = global::Windows.UI.Color.FromArgb(255, 255, 255, 255),
        }).AsTask(token).ConfigureAwait(false);
        var decoder = await BitmapDecoder.CreateAsync(output).AsTask(token).ConfigureAwait(false);
        return await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(token).ConfigureAwait(false);
    }

    private static async Task<SoftwareBitmap> DecodeFrame(BitmapFrame frame, CancellationToken token)
    {
        double scale = Math.Min(1, (double)OcrEngine.MaxImageDimension / Math.Max(frame.OrientedPixelWidth, frame.OrientedPixelHeight));
        var transform = new BitmapTransform { ScaledWidth = Limit(frame.OrientedPixelWidth * scale), ScaledHeight = Limit(frame.OrientedPixelHeight * scale), InterpolationMode = BitmapInterpolationMode.Fant };
        if (scale >= 1) transform = new BitmapTransform();
        return await frame.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb).AsTask(token).ConfigureAwait(false);
    }

    /// <summary>Renders one page for display (BGRA, top-down), at the same scale it was read.</summary>
    public static async Task<(byte[] Bgra, int Width, int Height)> RenderAsync(string path, int pageNumber, CancellationToken token)
    {
        byte[] bytes = await File.ReadAllBytesAsync(path, token).ConfigureAwait(false);
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(bytes.AsBuffer()).AsTask(token).ConfigureAwait(false);
        stream.Seek(0);
        SoftwareBitmap bitmap;
        if (Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            var pdf = await PdfDocument.LoadFromStreamAsync(stream).AsTask(token).ConfigureAwait(false);
            using var page = pdf.GetPage((uint)pageNumber - 1);
            bitmap = await RenderPdfPage(page, token).ConfigureAwait(false);
        }
        else
        {
            var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token).ConfigureAwait(false);
            bitmap = await DecodeFrame(await decoder.GetFrameAsync((uint)pageNumber - 1).AsTask(token).ConfigureAwait(false), token).ConfigureAwait(false);
        }
        using (bitmap)
        {
            var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
            bitmap.CopyToBuffer(pixels.AsBuffer());
            return (pixels, bitmap.PixelWidth, bitmap.PixelHeight);
        }
    }
}
