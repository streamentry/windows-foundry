using System.IO.Compression;
using System.Text;
using LocalSearch.Core;
using LocalSearch.Windows;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
using Xunit;

namespace LocalSearch.WindowsTests;

/// <summary>
/// The real pipeline on Windows: synthetic pages are rendered to pixels at scanner resolution and saved as
/// image-only PDFs (no text layer, like a scanner's output), then read with Windows.Data.Pdf + Windows.Media.Ocr.
/// </summary>
public sealed class ScannedPdfTests : IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "docfinder-scan-" + Guid.NewGuid().ToString("N")[..8])).FullName;
    private readonly string work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "docfinder-work-" + Guid.NewGuid().ToString("N")[..8])).FullName;

    public void Dispose()
    {
        foreach (string dir in new[] { root, work }) try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    [Fact]
    public void FindsIdsOnTheRightPageOfAnImageOnlyPdf()
    {
        Assert.True(ScanReader.IsAvailable, "Windows OCR needs at least one OCR language installed.");
        string scan = Path.Combine(root, "Archive 2024.pdf");
        WriteScannedPdf(scan,
        [
            ["Supply agreement", "Contract: CTR/41/207 signed by both parties", "Payment terms net thirty days"],
            ["Delivery note", "Invoice reference: INV-2026-5531", "Serial number: SN 7KQD-M4PX"],
        ]);
        Assert.DoesNotContain("INV-2026-5531", Encoding.Latin1.GetString(File.ReadAllBytes(scan)), StringComparison.Ordinal);

        var index = DocumentIndex.For(root);
        var coverage = index.Update(ScanReader.Read);
        Assert.Empty(coverage.Failed);
        Assert.Equal(2, coverage.Pages);

        var invoice = Assert.Single(index.Search("inv20265531").Hits);
        Assert.Equal(("Archive 2024.pdf", 2), (invoice.File, invoice.Page));
        var contract = Assert.Single(index.Search("CTR/41/207").Hits);
        Assert.Equal(1, contract.Page);
        Assert.Empty(index.Search("INV-2026-5532").Hits);
    }

    [Fact]
    public void DamagedPdfIsReportedNotSearchedAsEmpty()
    {
        File.WriteAllText(Path.Combine(root, "damaged.pdf"), "%PDF-1.4 this is not a real document");
        var coverage = DocumentIndex.For(root).Update(ScanReader.Read);
        Assert.Contains(coverage.Failed, f => f.StartsWith("damaged.pdf:", StringComparison.Ordinal));
    }

    // ---- synthetic scans ----

    private void WriteScannedPdf(string path, string[][] pages)
    {
        var images = pages.Select((lines, i) => Render(TextPdf(lines, Path.Combine(work, $"page{i}.pdf")), dpi: 150)).ToArray();
        WriteImagePdf(path, images);
    }

    private static string TextPdf(string[] lines, string path)
    {
        var content = new StringBuilder("BT /F1 12 Tf 72 720 Td 18 TL\n");
        foreach (string line in lines) content.Append('(').Append(line.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)")).Append(") Tj T*\n");
        content.Append("ET");
        WritePdf(path,
        [
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>"),
            Stream("", Encoding.ASCII.GetBytes(content.ToString())),
            Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"),
        ]);
        return path;
    }

    private sealed record Pixels(int Width, int Height, byte[] Rgb);

    private static Pixels Render(string pdfPath, double dpi)
    {
        var file = StorageFile.GetFileFromPathAsync(pdfPath).AsTask().GetAwaiter().GetResult();
        var pdf = PdfDocument.LoadFromFileAsync(file).AsTask().GetAwaiter().GetResult();
        using var page = pdf.GetPage(0);
        using var stream = new InMemoryRandomAccessStream();
        page.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = (uint)(page.Size.Width * dpi / 96) }).AsTask().GetAwaiter().GetResult();
        var decoder = BitmapDecoder.CreateAsync(stream).AsTask().GetAwaiter().GetResult();
        var data = decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, new BitmapTransform(),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage).AsTask().GetAwaiter().GetResult().DetachPixelData();
        int w = (int)decoder.PixelWidth, h = (int)decoder.PixelHeight;
        var rgb = new byte[w * h * 3];
        for (int i = 0, j = 0; i < data.Length; i += 4, j += 3) { rgb[j] = data[i + 2]; rgb[j + 1] = data[i + 1]; rgb[j + 2] = data[i]; }
        return new(w, h, rgb);
    }

    private static void WriteImagePdf(string path, Pixels[] images)
    {
        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{string.Join(' ', images.Select((_, i) => $"{3 + 3 * i} 0 R"))}] /Count {images.Length} >>"),
        };
        for (int i = 0; i < images.Length; i++)
        {
            int page = 3 + 3 * i;
            byte[] draw = Encoding.ASCII.GetBytes("q 612 0 0 792 0 0 cm /Im0 Do Q");
            using var packed = new MemoryStream();
            using (var z = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true)) z.Write(images[i].Rgb);
            objects.Add(Encoding.ASCII.GetBytes($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /XObject << /Im0 {page + 2} 0 R >> >> /Contents {page + 1} 0 R >>"));
            objects.Add(Stream("", draw));
            objects.Add(Stream($"/Type /XObject /Subtype /Image /Width {images[i].Width} /Height {images[i].Height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode", packed.ToArray()));
        }
        WritePdf(path, objects);
    }

    private static byte[] Stream(string dictionary, byte[] data)
    {
        using var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes($"<< {dictionary} /Length {data.Length} >>\nstream\n"));
        ms.Write(data);
        ms.Write(Encoding.ASCII.GetBytes("\nendstream"));
        return ms.ToArray();
    }

    private static void WritePdf(string path, IReadOnlyList<byte[]> objects)
    {
        using var fs = File.Create(path);
        var offsets = new List<long>();
        void W(string s) => fs.Write(Encoding.ASCII.GetBytes(s));
        W("%PDF-1.4\n");
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(fs.Position);
            W($"{i + 1} 0 obj\n");
            fs.Write(objects[i]);
            W("\nendobj\n");
        }
        long xref = fs.Position;
        W($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (long o in offsets) W($"{o:D10} 00000 n \n");
        W($"trailer << /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }
}
