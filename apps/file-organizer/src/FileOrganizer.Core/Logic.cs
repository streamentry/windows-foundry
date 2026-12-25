namespace FileOrganizer.Core;

public sealed record PlannedMove(string Source, string Destination, long Length, DateTime LastWriteUtc, bool Conflict);
public sealed record MoveResult(string File, bool Moved, string Message);
public sealed record MovePlan(string Root, IReadOnlyList<PlannedMove> Items);

public static class Organizer
{
    private static readonly Dictionary<string, string> Categories = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"]="Images", [".jpeg"]="Images", [".png"]="Images", [".webp"]="Images",
        [".gif"]="Images", [".heic"]="Images", [".bmp"]="Images", [".tiff"]="Images", [".tif"]="Images",
        [".pdf"]="Documents", [".txt"]="Documents", [".docx"]="Documents", [".xlsx"]="Documents",
        [".pptx"]="Documents", [".csv"]="Documents", [".md"]="Documents",
        [".zip"]="Archives", [".7z"]="Archives", [".rar"]="Archives",
        [".mp4"]="Video", [".mov"]="Video", [".mkv"]="Video", [".webm"]="Video",
        [".mp3"]="Audio", [".wav"]="Audio", [".flac"]="Audio", [".m4a"]="Audio"
    };
    internal const FileAttributes Excluded = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System;
    // Cloud files whose content is not on this PC (OneDrive Files On-Demand and other cloud sync providers) report
    // Offline, RECALL_ON_OPEN (0x40000) or RECALL_ON_DATA_ACCESS (0x400000). Reading one downloads it, or fails without a
    // connection, so the app never reads, hashes or moves such a file. .NET has no names for the two recall flags. A real
    // Cloud Files placeholder reports RECALL_ON_DATA_ACCESS to this app's process; it does not report Offline or its
    // reparse point to it, so the recall flags are the check that applies (CloudFilesPlaceholderTests, 2026-12-26).
    internal const FileAttributes NotLocal = FileAttributes.Offline | (FileAttributes)0x00040000 | (FileAttributes)0x00400000;
    public static bool IsNotLocal(FileAttributes attributes) => (attributes & NotLocal) != 0;
    internal static readonly StringComparison PathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    internal static string ValidRoot(string input)
    {
        if (string.IsNullOrWhiteSpace(input) || !Path.IsPathFullyQualified(input))
            throw new ArgumentException(ReviewText.Format("ErrEnterACompleteFolderPath"));
        var info = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(input)));
        if (OperatingSystem.IsWindows() && (input.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(info.Root.FullName).DriveType != DriveType.Fixed))
            throw new ArgumentException(ReviewText.Format("ErrChooseALocalFixedDriveFolder"));
        if (!info.Exists || info.Parent is null)
            throw new ArgumentException(ReviewText.Format("ErrChooseAnExistingFolderNotA"));
        for (DirectoryInfo? current = info; current is not null; current = current.Parent)
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException(ReviewText.Format("ErrJunctionsAndSymbolicLinksAreNot"));
        return info.FullName;
    }

    internal static string? Category(string source) => Categories.GetValueOrDefault(Path.GetExtension(source));
    internal static bool UnsafeDirectory(string path)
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
            if (category is null || (file.Attributes & (Excluded | NotLocal)) != 0) continue;
            string dir = Path.Combine(root, category);
            string destination = Path.Combine(dir, file.Name);
            bool conflict = UnsafeDirectory(dir) || File.Exists(destination) || Directory.Exists(destination);
            items.Add(new(file.FullName, destination, file.Length, file.LastWriteTimeUtc, conflict));
        }
        return new(root, items.AsReadOnly());
    }

}
