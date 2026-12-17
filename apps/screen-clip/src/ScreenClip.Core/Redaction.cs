using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace ScreenClip.Core;

/// <summary>An area to hide, in pixels from the captured window's top-left corner.</summary>
public readonly record struct MaskRect(int X, int Y, int Width, int Height);

/// <summary>
/// Solid-fill redaction: masked pixels are replaced with opaque black, never blurred or pixelated, so nothing
/// of the original can be recovered. <see cref="Leaks"/> checks decoded output before anything is saved.
/// </summary>
public static class Redaction
{
    public const int MaxMasks = 50;

    /// <summary>Parses one "x, y, width, height" per line. Areas are clipped to the image; ones fully outside are rejected.</summary>
    public static IReadOnlyList<MaskRect> ParseMasks(string text, int imageWidth, int imageHeight)
    {
        if (imageWidth <= 0 || imageHeight <= 0) throw new ArgumentException("Capture a window first.");
        var masks = new List<MaskRect>();
        int lineNumber = 0;
        // Text boxes may separate lines with \r alone (WinUI), \r\n or \n.
        foreach (string raw in text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            lineNumber++;
            string line = raw.Trim();
            if (line.Length == 0) continue;
            string[] parts = line.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length != 4 || !parts.All(p => int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)))
                throw new ArgumentException($"Line {lineNumber}: use x, y, width, height in whole pixels.");
            int[] v = parts.Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
            if (v[2] <= 0 || v[3] <= 0) throw new ArgumentException($"Line {lineNumber}: width and height must be above zero.");
            long left = Math.Max(0, v[0]), top = Math.Max(0, v[1]);
            long right = Math.Min(imageWidth, (long)v[0] + v[2]), bottom = Math.Min(imageHeight, (long)v[1] + v[3]);
            if (right <= left || bottom <= top) throw new ArgumentException($"Line {lineNumber}: the area is outside the {imageWidth}×{imageHeight} capture.");
            masks.Add(new((int)left, (int)top, (int)(right - left), (int)(bottom - top)));
            if (masks.Count > MaxMasks) throw new ArgumentException($"Use at most {MaxMasks} areas.");
        }
        return masks;
    }

    /// <summary>
    /// Turns a drag on the scaled preview into an area in captured pixels. Edges round outward, so the hidden area
    /// always covers everything under the drawn box. Returns null for a click or a drag under 2 pixels.
    /// </summary>
    public static MaskRect? FromDrag(double x1, double y1, double x2, double y2, double shownWidth, double shownHeight, int imageWidth, int imageHeight)
    {
        if (shownWidth <= 0 || shownHeight <= 0 || imageWidth <= 0 || imageHeight <= 0) return null;
        double sx = imageWidth / shownWidth, sy = imageHeight / shownHeight;
        int left = Math.Clamp((int)Math.Floor(Math.Min(x1, x2) * sx), 0, imageWidth);
        int top = Math.Clamp((int)Math.Floor(Math.Min(y1, y2) * sy), 0, imageHeight);
        int right = Math.Clamp((int)Math.Ceiling(Math.Max(x1, x2) * sx), 0, imageWidth);
        int bottom = Math.Clamp((int)Math.Ceiling(Math.Max(y1, y2) * sy), 0, imageHeight);
        if (right - left < 2 || bottom - top < 2) return null;
        return new(left, top, right - left, bottom - top);
    }

    /// <summary>The text form <see cref="ParseMasks"/> reads back.</summary>
    public static string Format(MaskRect m) => string.Create(CultureInfo.InvariantCulture, $"{m.X}, {m.Y}, {m.Width}, {m.Height}");

    /// <summary>Paints every masked pixel opaque black in a BGRA8 buffer.</summary>
    public static void Apply(Span<byte> bgra, int width, int height, IEnumerable<MaskRect> masks)
    {
        Check(bgra.Length, width, height);
        foreach (var m in masks)
            for (int y = m.Y; y < m.Y + m.Height; y++)
                bgra.Slice((y * width + m.X) * 4, m.Width * 4).Fill(0);
        foreach (var m in masks)
            for (int y = m.Y; y < m.Y + m.Height; y++)
                for (int x = m.X; x < m.X + m.Width; x++)
                    bgra[(y * width + x) * 4 + 3] = 255;
    }

    /// <summary>Number of pixels inside the masks that are not exactly opaque black. Must be zero before saving.</summary>
    public static int Leaks(ReadOnlySpan<byte> bgra, int width, int height, IEnumerable<MaskRect> masks)
    {
        Check(bgra.Length, width, height);
        int leaks = 0;
        foreach (var m in masks)
            for (int y = m.Y; y < m.Y + m.Height; y++)
                for (int x = m.X; x < m.X + m.Width; x++)
                {
                    int i = (y * width + x) * 4;
                    if (bgra[i] != 0 || bgra[i + 1] != 0 || bgra[i + 2] != 0 || bgra[i + 3] != 255) leaks++;
                }
        return leaks;
    }

    private static void Check(int length, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height * 4 != length) throw new ArgumentException("Pixel data does not match the image size.");
    }
}

/// <summary>Writes the offline bug bundle: report.md and the redacted screenshot, nothing else.</summary>
public static class Bundle
{
    public static void Write(Stream destination, string markdown, byte[] png, string imageName = "screenshot.png")
    {
        if (png.Length < 8 || png[0] != 0x89 || png[1] != (byte)'P') throw new ArgumentException("The screenshot is not a PNG.");
        using var zip = new ZipArchive(destination, ZipArchiveMode.Create, leaveOpen: true);
        var fixedTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero); // no capture time in the bundle
        var report = zip.CreateEntry("report.md", CompressionLevel.Optimal);
        report.LastWriteTime = fixedTime;
        using (var s = report.Open()) s.Write(Encoding.UTF8.GetBytes(markdown + $"\n## Screenshot\n\n![Screenshot]({imageName})\n"));
        var image = zip.CreateEntry(imageName, CompressionLevel.NoCompression);
        image.LastWriteTime = fixedTime;
        using (var s = image.Open()) s.Write(png);
    }
}
