using System.Globalization;

namespace BatchConverter.Core;

public enum CanvasMode { Fit, Pad }

/// <summary>Where the content goes on the output canvas. Infeasible is set when the contract cannot be met without upscaling.</summary>
public sealed record DeliveryPlan(uint ContentWidth, uint ContentHeight, uint CanvasWidth, uint CanvasHeight, uint OffsetX, uint OffsetY, string? Infeasible);

/// <summary>A user-declared delivery contract. Nothing here claims a marketplace accepts the output; it states the rules checked.</summary>
public sealed record DeliveryContract(int MaxWidth, int MaxHeight, long MaxBytes)
{
    public const string CurrentSchema = "windows-foundry/delivery-contract@1";
    public string Schema { get; init; } = CurrentSchema;
    public string Name { get; init; } = "Untitled contract";
    public int Revision { get; init; } = 1;
    /// <summary>Fit: within MaxWidth×MaxHeight. Pad: exactly MaxWidth×MaxHeight, content centred on Background.</summary>
    public CanvasMode Canvas { get; init; } = CanvasMode.Fit;
    /// <summary>Minimum longest side of the image content (not the padding). Images are never upscaled to reach it.</summary>
    public int MinLongestSide { get; init; }
    /// <summary>Colour used for transparent pixels and padding, #RRGGBB.</summary>
    public string Background { get; init; } = "#FFFFFF";
    public double QualityFloor { get; init; } = 0.45;
    /// <summary>Output file name without extension. Tokens: {name}, {index}, {index:000}.</summary>
    public string NamePattern { get; init; } = "{name}";

    public void Validate()
    {
        if (MaxWidth is < 1 or > 12000 || MaxHeight is < 1 or > 12000 || MaxBytes is < 1024 or > 50_000_000)
            throw new ArgumentException("Dimensions must be 1–12,000 and size 1 KB–50 MB.");
        if (Schema != CurrentSchema) throw new ArgumentException($"Unsupported contract schema '{Schema}'.");
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 100) throw new ArgumentException("Contract name must be 1–100 characters.");
        if (Revision is < 1 or > 1_000_000) throw new ArgumentException("Contract revision must be a positive number.");
        if (MinLongestSide < 0 || MinLongestSide > Math.Max(MaxWidth, MaxHeight))
            throw new ArgumentException("Minimum longest side must be between 0 and the larger maximum dimension.");
        _ = BackgroundRgb;
        if (double.IsNaN(QualityFloor) || QualityFloor is < 0.3 or > 0.95) throw new ArgumentException("Quality floor must be between 0.30 and 0.95.");
        DeliveryNames.ValidatePattern(NamePattern);
    }

    public (byte R, byte G, byte B) BackgroundRgb =>
        Background is { Length: 7 } b && b[0] == '#' && uint.TryParse(b.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb)
            ? ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : throw new ArgumentException("Background must be a colour like #FFFFFF.");

    public (uint Width, uint Height) Fit(uint width, uint height)
    {
        Validate();
        if (width == 0 || height == 0) throw new ArgumentException("Invalid image dimensions.");
        double ratio = Math.Min(1, Math.Min((double)MaxWidth / width, (double)MaxHeight / height));
        return ((uint)Math.Max(1, Math.Min(MaxWidth, Math.Floor(width * ratio))),
            (uint)Math.Max(1, Math.Min(MaxHeight, Math.Floor(height * ratio))));
    }

    /// <summary>Plans the output for an image whose displayed (orientation-applied) size is width×height.</summary>
    public DeliveryPlan Plan(uint width, uint height)
    {
        var (w, h) = Fit(width, height);
        string? infeasible = Math.Max(w, h) < MinLongestSide
            ? $"Image is {width}×{height}; the contract needs at least {MinLongestSide} px on the longest side and images are never upscaled."
            : null;
        return Canvas == CanvasMode.Pad
            ? new(w, h, (uint)MaxWidth, (uint)MaxHeight, ((uint)MaxWidth - w) / 2, ((uint)MaxHeight - h) / 2, infeasible)
            : new(w, h, w, h, 0, 0, infeasible);
    }

    /// <summary>The same plan with the content reduced by <paramref name="scale"/> (≤ 1), re-centred on a Pad canvas.
    /// Returns null when the reduced content would fall below MinLongestSide.</summary>
    public DeliveryPlan? Reduce(DeliveryPlan plan, double scale)
    {
        if (scale is <= 0 or > 1) throw new ArgumentOutOfRangeException(nameof(scale));
        uint w = Math.Max(1, (uint)Math.Floor(plan.ContentWidth * scale)), h = Math.Max(1, (uint)Math.Floor(plan.ContentHeight * scale));
        if (Math.Max(w, h) < Math.Max(1, MinLongestSide)) return null;
        return Canvas == CanvasMode.Pad
            ? plan with { ContentWidth = w, ContentHeight = h, OffsetX = (plan.CanvasWidth - w) / 2, OffsetY = (plan.CanvasHeight - h) / 2 }
            : plan with { ContentWidth = w, ContentHeight = h, CanvasWidth = w, CanvasHeight = h };
    }

    public bool Pass(uint width, uint height, ulong bytes) => width > 0 && height > 0 && width <= MaxWidth && height <= MaxHeight && bytes > 0 && bytes <= (ulong)MaxBytes;

    /// <summary>Checks a written file, as parsed by <see cref="JpegInspector"/>, against every rule of the contract. Empty means compliant.</summary>
    public IReadOnlyList<string> Check(JpegInfo info, long bytes)
    {
        var v = new List<string>();
        if (info.Error is not null) { v.Add("Not a valid JPEG: " + info.Error); return v; }
        if (!info.HasEndMarker) v.Add("JPEG end marker missing (file is truncated).");
        if (info.Components is not (1 or 3)) v.Add($"{info.Components} colour components; only RGB or greyscale JPEG is accepted.");
        if (Canvas == CanvasMode.Pad ? info.Width != MaxWidth || info.Height != MaxHeight : info.Width > MaxWidth || info.Height > MaxHeight)
            v.Add($"{info.Width}×{info.Height} does not meet {(Canvas == CanvasMode.Pad ? "exactly" : "at most")} {MaxWidth}×{MaxHeight}.");
        if (Canvas == CanvasMode.Fit && Math.Max(info.Width, info.Height) < MinLongestSide)
            v.Add($"Longest side {Math.Max(info.Width, info.Height)} px is below {MinLongestSide} px.");
        if (bytes <= 0 || bytes > MaxBytes) v.Add(string.Create(CultureInfo.InvariantCulture, $"{bytes:N0} bytes exceeds {MaxBytes:N0}."));
        var meta = new[] { (info.HasExif, "EXIF"), (info.HasXmp, "XMP"), (info.HasIptc, "IPTC"), (info.HasComment, "comment") }
            .Where(m => m.Item1).Select(m => m.Item2).ToArray();
        if (meta.Length > 0) v.Add("Metadata present: " + string.Join(", ", meta) + ".");
        if (info.HasIcc) v.Add("Embedded colour profile present; the contract delivers sRGB without a profile.");
        return v;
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
