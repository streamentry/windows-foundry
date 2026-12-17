using System.Globalization;
using System.Text;

namespace FileOrganizer.Tests;

/// <summary>Writes a one-page, text-only PDF (standard Helvetica, WinAnsi) for synthetic fixtures. Each line is a
/// list of (x, text) segments so two-column layouts can be produced.</summary>
public static class MiniPdf
{
    public static byte[] Create(IEnumerable<IReadOnlyList<(int X, string Text)>> lines, int fontSize = 11, string font = "Helvetica")
    {
        var content = new StringBuilder();
        int y = 790;
        foreach (var line in lines)
        {
            foreach (var (x, text) in line)
                content.Append(CultureInfo.InvariantCulture, $"BT /F1 {fontSize} Tf {x} {y} Td ({Escape(text)}) Tj ET\n");
            y -= fontSize + 7;
        }
        byte[] stream = Latin(content.ToString());
        var objects = new List<byte[]>
        {
            Latin("<< /Type /Catalog /Pages 2 0 R >>"),
            Latin("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),
            Latin("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>"),
            Latin($"<< /Type /Font /Subtype /Type1 /BaseFont /{font} /Encoding /WinAnsiEncoding >>"),
            Latin($"<< /Length {stream.Length} >>\nstream\n").Concat(stream).Concat(Latin("\nendstream")).ToArray(),
        };
        using var ms = new MemoryStream();
        void W(byte[] b) => ms.Write(b);
        W(Latin("%PDF-1.4\n"));
        var offsets = new List<long>();
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(ms.Position);
            W(Latin($"{i + 1} 0 obj\n")); W(objects[i]); W(Latin("\nendobj\n"));
        }
        long xref = ms.Position;
        W(Latin($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n"));
        foreach (long o in offsets) W(Latin($"{o:0000000000} 00000 n \n"));
        W(Latin($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n"));
        return ms.ToArray();
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    // WinAnsi: ASCII plus the few non-ASCII symbols the corpus uses.
    private static byte[] Latin(string s) => s.Select(c => c switch
    {
        '€' => (byte)0x80, '£' => (byte)0xA3, '¥' => (byte)0xA5,
        _ when c < 128 => (byte)c,
        _ => throw new ArgumentException($"Unsupported character {c} in fixture."),
    }).ToArray();
}
