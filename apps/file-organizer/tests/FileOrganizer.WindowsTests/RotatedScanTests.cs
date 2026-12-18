using FileOrganizer.Core;
using FileOrganizer.Windows;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
using Xunit;
using Xunit.Abstractions;

namespace FileOrganizer.Tests;

/// <summary>
/// Phone scans arrive turned: either the pixels themselves are rotated (scanner apps, screenshots of photos) or the
/// pixels are upright-for-the-sensor and an EXIF orientation tag says how to turn them (camera JPEGs).
/// Measured before the fix: EXIF-tagged turns read like upright scans (26/26), rotated pixels read nothing (0 values).
/// </summary>
public sealed class RotatedScanTests(ITestOutputHelper output) : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("invoice-rot-").FullName;
    public void Dispose() { try { Directory.Delete(root, true); } catch (IOException) { } }

    private static readonly Dictionary<int, BitmapRotation> Turn = new()
    { [0] = BitmapRotation.None, [90] = BitmapRotation.Clockwise90Degrees, [180] = BitmapRotation.Clockwise180Degrees, [270] = BitmapRotation.Clockwise270Degrees };

    /// <summary>Writes the upright scan as a JPEG turned by <paramref name="degrees"/>; with <paramref name="exif"/> it also tags the turn that undoes it.</summary>
    internal static string Turned(string png, int degrees, bool exif)
    {
        string jpg = Path.ChangeExtension(png, $".r{degrees}{(exif ? "x" : "")}.jpg");
        var src = StorageFile.GetFileFromPathAsync(png).AsTask().GetAwaiter().GetResult();
        using var input = src.OpenReadAsync().AsTask().GetAwaiter().GetResult();
        var decoder = BitmapDecoder.CreateAsync(input).AsTask().GetAwaiter().GetResult();
        using var bitmap = decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore).AsTask().GetAwaiter().GetResult();
        using var output = new InMemoryRandomAccessStream();
        var encoder = BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output).AsTask().GetAwaiter().GetResult();
        encoder.SetSoftwareBitmap(bitmap);
        encoder.BitmapTransform.Rotation = Turn[degrees];
        if (exif && degrees != 0)
        {
            // EXIF orientation that turns the stored pixels back upright: 6 = rotate 90 CW to view, 3 = 180, 8 = 270 CW.
            ushort tag = degrees switch { 90 => 8, 180 => 3, _ => 6 };
            encoder.BitmapProperties.SetPropertiesAsync([new("System.Photo.Orientation", new BitmapTypedValue(tag, global::Windows.Foundation.PropertyType.UInt16))]).AsTask().GetAwaiter().GetResult();
        }
        encoder.FlushAsync().AsTask().GetAwaiter().GetResult();
        output.Seek(0);
        using (var fs = File.Create(jpg)) output.AsStreamForRead().CopyTo(fs);
        return jpg;
    }

    private InvoiceCorpus.Score Measure(int degrees, bool exif) => Measure(root, degrees, exif, output);

    // The upright read on this machine is the baseline: Windows OCR builds differ (the GitHub runner pre-fills fewer values
    // than a desktop PC from the same scans), so a fixed count would test the OCR build rather than the rotation handling.
    private static readonly Lazy<InvoiceCorpus.Score> Upright = new(() =>
    {
        string dir = Directory.CreateTempSubdirectory("invoice-rot-base-").FullName;
        try { return Measure(dir, 0, false, null); }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    });

    private static InvoiceCorpus.Score Measure(string root, int degrees, bool exif, ITestOutputHelper? output)
    {
        var docs = InvoiceCorpus.Generate(12, seed: 9090);
        var reviews = new List<InvoiceReview>();
        foreach (var d in docs)
        {
            string pdf = Path.Combine(root, d.Name + ".pdf");
            File.WriteAllBytes(pdf, MiniPdf.Create(d.Lines.Select(l => (IReadOnlyList<(int, string)>)[(50, l)]), 11, "Helvetica"));
            string scan = Turned(OcrGroundTruthTests.RenderScan(pdf, 150), degrees, exif);
            var (a, b) = DocumentText.ReadTwice(scan);
            reviews.Add(InvoiceTextExtractor.Agree(InvoiceTextExtractor.Extract(d.Name, a, fromOcr: true), InvoiceTextExtractor.Extract(d.Name, b, fromOcr: true)));
        }
        var s = InvoiceCorpus.Evaluate(docs.Select(d => d.ForOcr()).ToArray(), reviews);
        output?.WriteLine($"rotated {degrees}{(exif ? " with EXIF tag" : " pixels")}: prefilled={s.Proposed} correct={s.Correct} accuracy={s.Precision:P1} notPrefilled={s.Missed}");
        return s;
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(90, false)]
    [InlineData(180, false)]
    [InlineData(270, false)]
    [InlineData(90, true)]
    [InlineData(180, true)]
    [InlineData(270, true)]
    public void RotatedScansReadLikeUprightOnes(int degrees, bool exif)
    {
        var s = Measure(degrees, exif);
        var upright = Upright.Value;
        output.WriteLine($"upright baseline on this machine: prefilled={upright.Proposed}");
        // Before the fix rotated pixels pre-filled 0 values. Upright pre-fills 26 of 47 fields on the dev PC, 19 on the runner.
        Assert.True(upright.Proposed >= 10, $"upright baseline only {upright.Proposed} values pre-filled");
        Assert.True(s.Proposed >= upright.Proposed * 0.9, $"only {s.Proposed} values pre-filled; upright read {upright.Proposed}");
        Assert.True(s.Precision >= 0.95, $"pre-fill accuracy {s.Precision:P1}");
    }
}
