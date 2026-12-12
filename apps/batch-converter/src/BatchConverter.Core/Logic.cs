namespace BatchConverter.Core;

public sealed record DeliveryContract(int MaxWidth, int MaxHeight, long MaxBytes)
{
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
        return ((uint)Math.Max(1, Math.Min(MaxWidth, Math.Floor(width * ratio))),
            (uint)Math.Max(1, Math.Min(MaxHeight, Math.Floor(height * ratio))));
    }
    public bool Pass(uint width, uint height, ulong bytes) => width > 0 && height > 0 && width <= MaxWidth && height <= MaxHeight && bytes > 0 && bytes <= (ulong)MaxBytes;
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
