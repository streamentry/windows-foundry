namespace Deskbar.Win32;

/// <summary>Pure layout and colour rules for the Win32 window, kept apart from the Windows calls so they can be tested.</summary>
public static class Layout
{
    /// <summary>One row of the vertical stack: its height and the gap after it, in device-independent pixels.</summary>
    public readonly record struct Row(int Height, int GapAfter);

    public readonly record struct Box(int X, int Y, int Width, int Height);

    /// <summary>Stacks rows top to bottom inside a padded client area, scaled from 96 DPI to <paramref name="dpi"/>.</summary>
    public static Box[] Stack(IReadOnlyList<Row> rows, int clientWidth, int dpi, int padding = 24)
    {
        int Scale(int v) => (int)Math.Round(v * dpi / 96.0);
        int x = Scale(padding), y = Scale(padding), width = Math.Max(0, clientWidth - 2 * x);
        var boxes = new Box[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            int h = Scale(rows[i].Height);
            boxes[i] = new Box(x, y, width, h);
            y += h + Scale(rows[i].GapAfter);
        }
        return boxes;
    }

    /// <summary>Width of a bar's filled part for a percentage, never outside the track.</summary>
    public static int Fill(int trackWidth, double percent) => (int)Math.Round(Math.Max(0, trackWidth) * Math.Clamp(percent, 0, 100) / 100);

    public readonly record struct Palette(uint Background, uint Text, uint Track, uint Fill);

    /// <summary>
    /// Colours as 0x00BBGGRR (Windows COLORREF). High contrast always wins and uses the system colours;
    /// otherwise light or dark following the Windows app theme, with the Windows accent colour for the bars.
    /// </summary>
    public static Palette Choose(bool highContrast, bool lightTheme, uint accent, Func<int, uint> systemColor) =>
        highContrast ? new(systemColor(5), systemColor(8), systemColor(17), systemColor(13)) // COLOR_WINDOW, WINDOWTEXT, GRAYTEXT, HIGHLIGHT
        : lightTheme ? new(0xF3F3F3, 0x1A1A1A, 0xC8C8C8, accent)
        : new(0x202020, 0xFFFFFF, 0x4A4A4A, accent);

    /// <summary>WCAG contrast ratio of two COLORREF colours.</summary>
    public static double Contrast(uint a, uint b)
    {
        static double Channel(uint c) { double s = c / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        static double Luminance(uint c) => 0.2126 * Channel(c & 0xFF) + 0.7152 * Channel((c >> 8) & 0xFF) + 0.0722 * Channel((c >> 16) & 0xFF);
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }
}
