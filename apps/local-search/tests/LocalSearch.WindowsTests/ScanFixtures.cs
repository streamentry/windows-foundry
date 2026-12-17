using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;
using LocalSearch.Core;

namespace LocalSearch.WindowsTests;

/// <summary>Where an identifier was printed: file, 1-based page and its box relative to the page.</summary>
public sealed record Planted(string Id, string File, int Page, PageBox Box);

/// <summary>
/// Synthetic "scans": pages rendered as images at 200 dpi with a slight skew, speckle noise and JPEG compression, then
/// stored as image-only PDFs (no text layer) or multi-page TIFFs. Every planted identifier's page and box is recorded.
/// </summary>
public static class ScanFixtures
{
    public const int PageWidth = 1700, PageHeight = 2200; // US Letter at 200 dpi
    private static readonly string[] Fonts = ["Arial", "Times New Roman", "Courier New", "Segoe UI", "Georgia", "Verdana"];
    private static readonly string[] Labels = ["Serial No.", "Invoice ref", "Part number", "Contract", "Asset tag", "Policy"];
    private static readonly string[] Filler = ("the supplier shall deliver goods described in schedule within thirty days of order payment terms apply " +
        "warranty covers defects in materials and workmanship for twelve months from installation date customer must report " +
        "faults promptly and keep proof of purchase for inspection").Split(' ');

    public sealed record PageSpec(IReadOnlyList<(string Label, string Id)> Ids, bool Blank = false);

    /// <summary>Renders one page; returns the JPEG bytes and the box of each identifier (relative to the page).</summary>
    public static (byte[] Jpeg, IReadOnlyList<PageBox> Boxes) RenderPage(PageSpec spec, Random random)
    {
        using var bitmap = new Bitmap(PageWidth, PageHeight, PixelFormat.Format24bppRgb);
        bitmap.SetResolution(200, 200);
        var boxes = new List<PageBox>();
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.FromArgb(250, 249, 245));
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            float angle = (float)(random.NextDouble() * 1.6 - 0.8);
            g.TranslateTransform(PageWidth / 2f, PageHeight / 2f);
            g.RotateTransform(angle);
            g.TranslateTransform(-PageWidth / 2f, -PageHeight / 2f);
            if (!spec.Blank)
            {
                var slots = Enumerable.Range(0, 22).OrderBy(_ => random.Next()).Take(spec.Ids.Count).Order().ToArray();
                int next = 0;
                float y = 170;
                for (int row = 0; row < 22; row++, y += 85)
                {
                    using var font = new Font(Fonts[random.Next(Fonts.Length)], random.Next(11, 15), FontStyle.Regular, GraphicsUnit.Point);
                    if (next < slots.Length && slots[next] == row)
                    {
                        var (label, id) = spec.Ids[next++];
                        float x = 150;
                        g.DrawString(label + ":", font, Brushes.Black, x, y);
                        x += g.MeasureString(label + ": ", font).Width + 10;
                        g.DrawString(id, font, Brushes.Black, x, y);
                        var size = g.MeasureString(id, font);
                        boxes.Add(Transform(g, new RectangleF(x, y, size.Width, size.Height)));
                    }
                    else
                    {
                        string text = string.Join(' ', Enumerable.Range(0, random.Next(6, 11)).Select(_ => Filler[random.Next(Filler.Length)]));
                        g.DrawString(text, font, Brushes.Black, 150, y);
                    }
                }
            }
        }
        Speckle(bitmap, random);
        using var output = new MemoryStream();
        var jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var parameters = new EncoderParameters(1);
        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)random.Next(55, 80));
        bitmap.Save(output, jpeg, parameters);
        return (output.ToArray(), boxes);
    }

    private static PageBox Transform(Graphics g, RectangleF r)
    {
        PointF[] corners = [new(r.Left, r.Top), new(r.Right, r.Top), new(r.Left, r.Bottom), new(r.Right, r.Bottom)];
        g.Transform.TransformPoints(corners);
        return new(corners.Min(p => p.X) / PageWidth, corners.Min(p => p.Y) / PageHeight, corners.Max(p => p.X) / PageWidth, corners.Max(p => p.Y) / PageHeight);
    }

    private static void Speckle(Bitmap bitmap, Random random)
    {
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
        try
        {
            var row = new byte[data.Stride];
            for (int y = 0; y < bitmap.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                for (int i = 0; i < bitmap.Width * 3; i++)
                {
                    int n = row[i] + random.Next(-12, 13);
                    if (random.Next(4000) == 0) n = random.Next(60, 140); // dust
                    row[i] = (byte)Math.Clamp(n, 0, 255);
                }
                System.Runtime.InteropServices.Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
            }
        }
        finally { bitmap.UnlockBits(data); }
    }

    /// <summary>Image-only PDF: one JPEG per page, no text layer, written with a correct cross-reference table.</summary>
    public static byte[] Pdf(IReadOnlyList<byte[]> jpegPages)
    {
        var output = new MemoryStream();
        var offsets = new List<long>();
        void Text(string s) { var b = Encoding.ASCII.GetBytes(s); output.Write(b); }
        void Begin(int number) { offsets.Add(output.Position); Text($"{number} 0 obj\n"); }
        int n = jpegPages.Count;
        // Objects: 1 catalog, 2 pages, then per page: page, content, image.
        Text("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");
        Begin(1); Text("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        Begin(2); Text("<< /Type /Pages /Count " + n + " /Kids [" + string.Join(' ', Enumerable.Range(0, n).Select(i => $"{3 + i * 3} 0 R")) + "] >>\nendobj\n");
        for (int i = 0; i < n; i++)
        {
            int page = 3 + i * 3, content = page + 1, image = page + 2;
            Begin(page); Text($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /XObject << /Im0 {image} 0 R >> >> /Contents {content} 0 R >>\nendobj\n");
            string draw = "q 612 0 0 792 0 0 cm /Im0 Do Q";
            Begin(content); Text($"<< /Length {draw.Length} >>\nstream\n{draw}\nendstream\nendobj\n");
            Begin(image); Text($"<< /Type /XObject /Subtype /Image /Width {PageWidth} /Height {PageHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpegPages[i].Length} >>\nstream\n");
            output.Write(jpegPages[i]);
            Text("\nendstream\nendobj\n");
        }
        long xref = output.Position;
        Text($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (long o in offsets) Text(o.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
        Text($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return output.ToArray();
    }

    /// <summary>Multi-page TIFF of the same pages (CCITT-free, LZW colour), as many document scanners produce.</summary>
    public static byte[] Tiff(IReadOnlyList<byte[]> jpegPages)
    {
        var tiff = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Tiff.Guid);
        using var output = new MemoryStream();
        var images = jpegPages.Select(j => (Bitmap)Image.FromStream(new MemoryStream(j))).ToArray();
        try
        {
            using var first = new EncoderParameters(2);
            first.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag, (long)EncoderValue.MultiFrame);
            first.Param[1] = new EncoderParameter(System.Drawing.Imaging.Encoder.Compression, (long)EncoderValue.CompressionLZW);
            images[0].Save(output, tiff, first);
            using var more = new EncoderParameters(1);
            for (int i = 1; i < images.Length; i++)
            {
                more.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag, (long)EncoderValue.FrameDimensionPage);
                images[0].SaveAdd(images[i], more);
            }
            more.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag, (long)EncoderValue.Flush);
            images[0].SaveAdd(more);
        }
        finally { foreach (var image in images) image.Dispose(); }
        return output.ToArray();
    }

    /// <summary>An identifier like "AB81-3813-K" or "INV-2026-004571": letters and digits in 2–3 groups.</summary>
    public static string NewId(Random random)
    {
        const string letters = "ABCDEFGHJKMNPRTUVWXY", digits = "0123456789";
        string Group(int length, bool letter) => new([.. Enumerable.Range(0, length).Select(_ => letter ? letters[random.Next(letters.Length)] : digits[random.Next(digits.Length)])]);
        return random.Next(3) switch
        {
            0 => $"{Group(2, true)}{Group(2, false)}-{Group(4, false)}-{Group(1, true)}",
            1 => $"INV-{random.Next(2019, 2027)}-{Group(6, false)}",
            _ => $"{Group(3, true)} {Group(3, false)}-{Group(4, false)}",
        };
    }

    /// <summary>The same identifier with one digit changed to one OCR does not confuse with it (never 0/O, 1/I, 5/S, 8/B, 2/Z, 6/G).</summary>
    public static string NearMiss(string id, Random random)
    {
        var positions = Enumerable.Range(0, id.Length).Where(i => char.IsDigit(id[i])).ToArray();
        int at = positions[random.Next(positions.Length)];
        char original = id[at], replacement;
        do replacement = "34679"[random.Next(5)];
        while (replacement == original || IdMatcher.Fold(replacement) == IdMatcher.Fold(original));
        return id[..at] + replacement + id[(at + 1)..];
    }
}
