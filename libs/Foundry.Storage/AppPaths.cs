namespace Foundry.Storage;

public static class AppPaths
{
    public static string Local(string slug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        if (slug.Length > 64 || slug[0] is < 'a' or > 'z' ||
            slug.EndsWith('-') || slug.Contains("--", StringComparison.Ordinal) ||
            slug.Any(c => !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')) ||
            slug is "con" or "prn" or "aux" or "nul" ||
            (slug.Length == 4 && (slug.StartsWith("com", StringComparison.Ordinal) ||
            slug.StartsWith("lpt", StringComparison.Ordinal)) && slug[3] is >= '1' and <= '9'))
            throw new ArgumentException("Invalid app slug.", nameof(slug));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WindowsFoundry", slug);
    }
}
