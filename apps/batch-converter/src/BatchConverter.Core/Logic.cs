namespace BatchConverter.Core;

public sealed record DeliveryContract(int MaxWidth, int MaxHeight, long MaxBytes)
{
    /// <summary>Photos up to this size are decoded in full; larger ones are scaled while decoding.</summary>
    public const ulong FullDecodePixels = 30_000_000;
    /// <summary>Largest source accepted (scaled on decode, so memory stays bounded).</summary>
    public const ulong MaxSourcePixels = 120_000_000;
    /// <summary>JPEG quality tried from best to worst; the first output that meets the contract is kept.</summary>
    public static readonly float[] QualitySteps = [.95f, .90f, .85f, .80f, .75f, .70f, .65f, .60f, .55f, .50f, .45f, .40f, .35f, .30f, .25f];
    /// <summary>Below this quality the output meets the contract but is flagged for a visual check.</summary>
    public const float LowQualityBelow = .45f;
    public static bool IsLowQuality(float quality) => quality < LowQualityBelow - 0.001f;

    public void Validate()
    {
        if (MaxWidth is < 1 or > 12000 || MaxHeight is < 1 or > 12000 || MaxBytes is < 1024 or > 50_000_000)
            throw new ArgumentException("Dimensions must be 1–12,000 and size 1 KB–50 MB.");
    }
    public (uint Width, uint Height) Fit(uint width, uint height)
    {
        Validate();
        if (width == 0 || height == 0) throw new ArgumentException("Invalid image dimensions.");
        double ratio = Math.Min(1, Math.Min((double)MaxWidth / width, (double)MaxHeight / height));
        // Round to nearest (not down): the bound side stays exact, the free side keeps the aspect ratio within 0.5 px.
        return ((uint)Math.Max(1, Math.Min(MaxWidth, Math.Round(width * ratio))),
            (uint)Math.Max(1, Math.Min(MaxHeight, Math.Round(height * ratio))));
    }

    /// <summary>A smaller size with the same aspect ratio, for suggesting what would fit when the byte limit cannot be met.</summary>
    public static (uint Width, uint Height) Scale((uint Width, uint Height) size, double factor) =>
        ((uint)Math.Max(1, Math.Round(size.Width * factor)), (uint)Math.Max(1, Math.Round(size.Height * factor)));
    public bool Pass(uint width, uint height, ulong bytes) => width > 0 && height > 0 && width <= MaxWidth && height <= MaxHeight && bytes > 0 && bytes <= (ulong)MaxBytes;
}

/// <summary>
/// Structural checks on JPEG bytes. Measured (2026-12-16): Windows imaging decodes a truncated JPEG without an
/// error and fills the missing rows, so a damaged photo would otherwise be delivered as compliant.
/// </summary>
public static class JpegCheck
{
    /// <summary>Null when the file looks like a complete JPEG; otherwise the reason it must not be delivered.</summary>
    public static string? Problem(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8) return "not a JPEG file (its contents are another format)";
        // Entropy-coded data stuffs 0xFF as FF 00, so FF DA / FF D9 here are real markers.
        int scan = IndexOfMarker(data, 0xDA, 2);
        if (scan < 0) return "JPEG has no image data";
        if (IndexOfMarker(data, 0xD9, scan + 2) < 0) return "JPEG data ends early: the file is damaged or incomplete";
        return null;
    }

    private static int IndexOfMarker(ReadOnlySpan<byte> data, byte marker, int from)
    {
        for (int i = from; i + 1 < data.Length; i++)
            if (data[i] == 0xFF && data[i + 1] == marker) return i;
        return -1;
    }
}

/// <summary>Pixel checks on decoded BGRA8 data.</summary>
public static class PixelCheck
{
    /// <summary>True when any pixel is not fully opaque (alpha below 255).</summary>
    public static bool HasTransparency(ReadOnlySpan<byte> bgra)
    {
        if (bgra.Length % 4 != 0) throw new ArgumentException("BGRA data must be whole pixels.");
        for (int i = 3; i < bgra.Length; i += 4)
            if (bgra[i] != 255) return true;
        return false;
    }
}

public static class DeliveryPaths
{
    public static string LocalFolder(string path)
    {
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("Enter full folder paths.");
        var dir = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)));
        if (!dir.Exists || dir.Parent is null) throw new ArgumentException("Choose an existing non-root folder.");
        if (OperatingSystem.IsWindows() && path.StartsWith(@"\\", StringComparison.Ordinal)) throw new ArgumentException("Network folders are unsupported.");
        for (DirectoryInfo? current = dir; current is not null; current = current.Parent)
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked folders are unsupported.");
        return dir.FullName;
    }

    public static string CreateOutput(string source, string parent)
    {
        string a = LocalFolder(source), b = LocalFolder(parent);
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (a.Equals(b, cmp) || b.StartsWith(a + Path.DirectorySeparatorChar, cmp) || a.StartsWith(b + Path.DirectorySeparatorChar, cmp))
            throw new ArgumentException("Use a separate, non-overlapping output parent.");
        string path = Path.Combine(b, "delivery-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
