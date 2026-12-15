using System.Diagnostics;
using FileOrganizer.Core;
using FileOrganizer.Windows;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;
using Xunit;
using Xunit.Abstractions;

namespace FileOrganizer.Tests;

/// <summary>
/// Real pipeline on real Windows: synthetic invoices are written as actual PDF files (and low-resolution PNG
/// "scans" rendered from them), read with Windows.Data.Pdf + Windows.Media.Ocr, and extracted.
/// Gate: nothing read by OCR is ever accepted automatically (every value is a pre-filled candidate), and ambiguous
/// documents carry their reason. Pre-fill accuracy is measured and reported; the 85% floor is only a regression guard
/// against a broken OCR path, not a product claim. History: a 99% auto-proposal gate held on tuned sets but failed a
/// fresh held-out font (Courier-Bold 10: 91.5%) and differed on the GitHub runner's OCR build, so it was withdrawn.
/// </summary>
public sealed class OcrGroundTruthTests : IDisposable
{
    private readonly ITestOutputHelper output;
    private readonly string root = Path.Combine(Path.GetTempPath(), "invoice-ocr-gt-" + Guid.NewGuid().ToString("N")[..8]);

    public OcrGroundTruthTests(ITestOutputHelper output) { this.output = output; Directory.CreateDirectory(root); }
    public void Dispose() { try { Directory.Delete(root, true); } catch (IOException) { } }

    // Layout 3 is a two-column letterhead: put the label/value block in a right-hand column so OCR sees separate lines.
    private static IReadOnlyList<(int, string)> Segments(SyntheticInvoice doc, string line)
    {
        if (doc.Layout == 3)
            foreach (string label in new[] { " Invoice No:", " Date:" })
            {
                int at = line.IndexOf(label, StringComparison.Ordinal);
                if (at > 0) return [(50, line[..at]), (330, line[(at + 1)..])];
            }
        return [(50, line)];
    }

    private string WritePdf(SyntheticInvoice doc) => WritePdf(doc, "Helvetica", 11);

    private string WritePdf(SyntheticInvoice doc, string font, int size)
    {
        string path = Path.Combine(root, doc.Name + "-" + font + ".pdf");
        File.WriteAllBytes(path, MiniPdf.Create(doc.Lines.Select(l => Segments(doc, l)), size, font));
        return path;
    }

    internal static string RenderScan(string pdfPath, double dpi)
    {
        var file = StorageFile.GetFileFromPathAsync(pdfPath).AsTask().GetAwaiter().GetResult();
        var pdf = PdfDocument.LoadFromFileAsync(file).AsTask().GetAwaiter().GetResult();
        using var page = pdf.GetPage(0);
        using var stream = new InMemoryRandomAccessStream();
        page.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = (uint)(page.Size.Width * dpi / 96) }).AsTask().GetAwaiter().GetResult();
        string png = Path.ChangeExtension(pdfPath, $".{(int)dpi}dpi.png");
        using (var fs = File.Create(png)) stream.AsStreamForRead().CopyTo(fs);
        return png;
    }

    private (InvoiceCorpus.Score Score, double MsPerDoc) Run(IReadOnlyList<SyntheticInvoice> docs, Func<SyntheticInvoice, string> file)
    {
        var reviews = new List<InvoiceReview>();
        var clock = Stopwatch.StartNew();
        foreach (var d in docs)
        {
            var (first, second) = DocumentText.ReadTwice(file(d));
            var agreed = InvoiceTextExtractor.Agree(InvoiceTextExtractor.Extract(d.Name, first, fromOcr: true), InvoiceTextExtractor.Extract(d.Name, second, fromOcr: true));
            var shown = InvoiceTextExtractor.Prefill(agreed);
            foreach (string field in InvoiceCorpus.Fields)
                Assert.True(shown.ValueOf(field) is null, $"{d.Name}: OCR value for {field} was accepted without confirmation");
            Assert.True(shown.RequiresReview);
            reviews.Add(agreed);
        }
        double ms = clock.Elapsed.TotalMilliseconds / docs.Count;
        return (InvoiceCorpus.Evaluate(docs.Select(d => d.ForOcr()).ToArray(), reviews), ms);
    }

    private void Report(string label, InvoiceCorpus.Score s, double ms)
    {
        output.WriteLine($"{label}: documents={s.Documents} prefilled={s.Proposed} prefilledCorrect={s.Correct} prefillAccuracy={s.Precision:P2} prefilledWhereReviewDue={s.FalseProposals} notPrefilled={s.Missed} unroutedAmbiguous={s.UnroutedAmbiguous} ms/doc={ms:F0}");
        foreach (var e in s.Errors.Take(30)) output.WriteLine("  " + e);
    }

    [Fact]
    public void RealPdfsThroughWindowsOcrArePrefilledNeverAccepted()
    {
        Assert.True(DocumentText.IsAvailable, "No Windows OCR language installed");
        var docs = InvoiceCorpus.Generate(64, seed: 777);
        var (s, ms) = Run(docs, WritePdf);
        Report("PDF 300 dpi render", s, ms);
        Assert.Equal(0, s.UnroutedAmbiguous);
        Assert.True(s.Precision >= 0.85, $"pre-fill accuracy {s.Precision:P2} is below the regression floor");
    }

    [Fact]
    public void LowResolutionScansArePrefilledNeverAccepted()
    {
        var docs = InvoiceCorpus.Generate(24, seed: 4242);
        var (s, ms) = Run(docs, d => RenderScan(WritePdf(d), 110));
        Report("PNG 110 dpi scan", s, ms);
        Assert.Equal(0, s.UnroutedAmbiguous);
        Assert.True(s.Precision >= 0.85, $"pre-fill accuracy {s.Precision:P2} is below the regression floor");
    }

    /// <summary>Held out: seeds and fonts never used while the rules were tuned.</summary>
    [Theory]
    [InlineData("Times-Roman", 11, 90001)]
    [InlineData("Courier", 10, 90002)]
    [InlineData("Helvetica-Bold", 9, 90005)]
    [InlineData("Times-Bold", 12, 90006)]
    [InlineData("Courier-Bold", 11, 90007)]
    [InlineData("Helvetica-Oblique", 10, 90011)]
    [InlineData("Times-Italic", 11, 90012)]
    [InlineData("Courier-Oblique", 12, 90013)]
    // Final held-out set, added after the last rule change and evaluated once (2026-12-15).
    [InlineData("Helvetica", 12, 91001)]
    [InlineData("Times-Roman", 9, 91002)]
    [InlineData("Courier", 11, 91003)]
    [InlineData("Helvetica-BoldOblique", 11, 91004)]
    [InlineData("Times-BoldItalic", 10, 91005)]
    // Fresh held-out set, added after the OCR ID/supplier policy change (made after the CI runner result), evaluated once per machine.
    [InlineData("Helvetica", 11, 92001)]
    [InlineData("Courier-Bold", 10, 92002)]
    [InlineData("Times-Roman", 12, 92003)]
    public void HeldOutFontsArePrefilledNeverAccepted(string font, int size, int seed)
    {
        var docs = InvoiceCorpus.Generate(40, seed);
        var (s, ms) = Run(docs, d => WritePdf(d, font, size));
        Report($"held-out {font} {size}pt", s, ms);
        Assert.Equal(0, s.UnroutedAmbiguous);
        Assert.True(s.Precision >= 0.85, $"pre-fill accuracy {s.Precision:P2} is below the regression floor");
    }

    [Fact]
    public void CorruptPdfIsReportedNotGuessed()
    {
        string bad = Path.Combine(root, "broken.pdf");
        File.WriteAllText(bad, "%PDF-1.4 this is not a real pdf");
        Assert.Throws<IOException>(() => DocumentText.Read(bad));
    }
}
