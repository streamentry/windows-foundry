namespace FileOrganizer.Core;

public sealed record PlannedMove(string Source, string Destination, long Length, DateTime LastWriteUtc, bool Conflict);
public sealed record MoveResult(string File, bool Moved, string Message);
public sealed record MovePlan(string Root, IReadOnlyList<PlannedMove> Items);

public static class Organizer
{
    private static readonly Dictionary<string, string> Categories = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"]="Images", [".jpeg"]="Images", [".png"]="Images", [".webp"]="Images",
        [".gif"]="Images", [".heic"]="Images", [".bmp"]="Images", [".tiff"]="Images",
        [".pdf"]="Documents", [".txt"]="Documents", [".docx"]="Documents", [".xlsx"]="Documents",
        [".pptx"]="Documents", [".csv"]="Documents", [".md"]="Documents",
        [".zip"]="Archives", [".7z"]="Archives", [".rar"]="Archives",
        [".mp4"]="Video", [".mov"]="Video", [".mkv"]="Video", [".webm"]="Video",
        [".mp3"]="Audio", [".wav"]="Audio", [".flac"]="Audio", [".m4a"]="Audio"
    };
    private const FileAttributes Excluded = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System;
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static string ValidRoot(string input)
    {
        if (string.IsNullOrWhiteSpace(input) || !Path.IsPathFullyQualified(input))
            throw new ArgumentException("Enter a complete folder path.");
        var info = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(input)));
        if (!info.Exists || info.Parent is null)
            throw new ArgumentException("Choose an existing folder, not a drive root.");
        for (DirectoryInfo? current = info; current is not null; current = current.Parent)
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Junctions and symbolic links are not supported.");
        return info.FullName;
    }

    private static string? Category(string source) => Categories.GetValueOrDefault(Path.GetExtension(source));
    private static bool UnsafeDirectory(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            return (attributes & FileAttributes.ReparsePoint) != 0 || (attributes & FileAttributes.Directory) == 0;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    public static MovePlan Preview(string input)
    {
        string root = ValidRoot(input);
        var items = new List<PlannedMove>();
        foreach (string path in Directory.EnumerateFiles(root).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            var file = new FileInfo(path);
            string? category = Category(file.Name);
            if (category is null || (file.Attributes & Excluded) != 0) continue;
            string dir = Path.Combine(root, category);
            string destination = Path.Combine(dir, file.Name);
            bool conflict = UnsafeDirectory(dir) || File.Exists(destination) || Directory.Exists(destination);
            items.Add(new(file.FullName, destination, file.Length, file.LastWriteTimeUtc, conflict));
        }
        return new(root, items.AsReadOnly());
    }

    public static IReadOnlyList<MoveResult> Apply(MovePlan plan)
    {
        string root = ValidRoot(plan.Root);
        var results = new List<MoveResult>();
        foreach (var item in plan.Items)
        {
            string name = Path.GetFileName(item.Source);
            try
            {
                if (item.Conflict) throw new IOException("Conflict in preview; skipped.");
                string? category = Category(name);
                if (category is null || !string.Equals(Path.GetFullPath(item.Source), Path.Combine(root, name), PathComparison))
                    throw new IOException("Source outside selected folder.");
                var source = new FileInfo(item.Source);
                if (!source.Exists || (source.Attributes & Excluded) != 0 ||
                    source.Length != item.Length || source.LastWriteTimeUtc != item.LastWriteUtc)
                    throw new IOException("Source changed after preview.");
                string dir = Path.Combine(root, category);
                string destination = Path.Combine(dir, name);
                if (!string.Equals(destination, item.Destination, PathComparison) || UnsafeDirectory(dir))
                    throw new IOException("Unsafe destination.");
                Directory.CreateDirectory(dir);
                if (UnsafeDirectory(dir)) throw new IOException("Unsafe destination.");
                File.Move(source.FullName, destination, overwrite: false);
                results.Add(new(name, true, category));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                results.Add(new(name, false, ex.Message));
            }
        }
        return results.AsReadOnly();
    }
}
