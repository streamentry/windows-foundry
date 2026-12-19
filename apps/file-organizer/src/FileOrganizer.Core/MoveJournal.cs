using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FileOrganizer.Core;

public enum RecoveryState { OriginalPresent, Moved, NeedsReview }
public enum JournalBoundary { IntentPersisted, FileMoved, FileRestored }

public sealed record RecoveryEntry(string File, string Destination, RecoveryState State, string Detail);
public sealed record RecoveryBatch(string Id, bool Finished, IReadOnlyList<RecoveryEntry> Entries)
{
    public int CanRestore => Entries.Count(e => e.State == RecoveryState.Moved);
    public int NeedsReview => Entries.Count(e => e.State == RecoveryState.NeedsReview);
}

/// <param name="Target">Null for a category move (Category\Name). Otherwise a relative path under <see cref="InvoiceFiling.Folder"/>
/// for a confirmed, renamed invoice. Journals written before this field existed read it as null.</param>
internal sealed record MoveIntent(string Root, string Name, string Category, long Length, DateTime LastWriteUtc, string Sha256, string? Target = null);
[JsonSerializable(typeof(MoveIntent))]
internal partial class JournalJsonContext : JsonSerializerContext { }

// Local write-ahead intent files. Persist intent before touching the user's file.
// Ordinary process termination is recoverable from source/destination evidence;
// hostile concurrent path replacement and power-loss durability are not qualified.
public sealed class MoveJournal
{
    private readonly string storage;
    private readonly Action<JournalBoundary>? checkpoint;
    public MoveJournal(string journalDirectory, Action<JournalBoundary>? checkpoint = null)
    {
        if (!Path.IsPathFullyQualified(journalDirectory)) throw new ArgumentException(ReviewText.Format("ErrJournalRequiresAnAbsolutePath"));
        storage = Path.GetFullPath(journalDirectory);
        this.checkpoint = checkpoint;
    }

    private static bool ExpectedFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private string Store(string root)
    {
        string key = OperatingSystem.IsWindows() ? root.ToUpperInvariant() : root;
        string directory = Path.Combine(storage, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))));
        if (directory.Equals(root, Organizer.PathComparison) ||
            root.StartsWith(Path.TrimEndingDirectorySeparator(storage) + Path.DirectorySeparatorChar, Organizer.PathComparison) ||
            storage.Equals(root, Organizer.PathComparison))
            throw new ArgumentException(ReviewText.Format("ErrDoNotOrganizeTheApplicationJournal"));
        Directory.CreateDirectory(directory);
        return Organizer.ValidRoot(directory);
    }

    private static FileStream Lock(string store)
    {
        string path = Path.Combine(store, ".lock");
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException(ReviewText.Format("ErrLinkedJournalLock"));
        return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private static string? Latest(string store)
    {
        var batches = Directory.EnumerateDirectories(store).OrderByDescending(p => p, StringComparer.Ordinal).ToArray();
        foreach (string batch in batches)
        {
            string id = Path.GetFileName(batch);
            if (id.Length != 52 || id[19] != '-' ||
                !long.TryParse(id.AsSpan(0, 19), NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
                !Guid.TryParseExact(id[20..], "N", out _))
                throw new IOException(ReviewText.Format("ErrUnrecognizedJournalFolderInspectManually"));
            Organizer.ValidRoot(batch);
        }
        return batches.FirstOrDefault();
    }

    private static bool Finished(string batch) => File.Exists(Path.Combine(batch, "finished"));

    private static void MarkFinished(string batch)
    {
        if (Finished(batch)) return;
        using var stream = new FileStream(Path.Combine(batch, "finished"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Flush(flushToDisk: true);
    }

    private static void Persist(string batch, int index, MoveIntent intent)
    {
        string final = Path.Combine(batch, index.ToString("D8", CultureInfo.InvariantCulture) + ".json");
        string temporary = final + ".pending";
        using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, intent, JournalJsonContext.Default.MoveIntent);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temporary, final, overwrite: false);
    }

    private static bool Exists(string path)
    {
        try { _ = File.GetAttributes(path); return true; }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    private static string Fingerprint(string path, long length, DateTime lastWriteUtc)
    {
        var file = new FileInfo(path);
        if (!file.Exists || (file.Attributes & (Organizer.Excluded | Organizer.NotLocal | FileAttributes.Directory)) != 0 ||
            file.Length != length || file.LastWriteTimeUtc != lastWriteUtc)
            throw new IOException(ReviewText.Format("ErrFileChangedIsInaccessibleOrIs"));
        string hash;
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            if (stream.Length != length) throw new IOException(ReviewText.Format("ErrFileChangedDuringRead"));
            hash = Convert.ToHexString(SHA256.HashData(stream));
            if (stream.Length != length) throw new IOException(ReviewText.Format("ErrFileChangedDuringRead"));
        }
        file.Refresh();
        if (!file.Exists || file.Length != length || file.LastWriteTimeUtc != lastWriteUtc ||
            (file.Attributes & (Organizer.Excluded | Organizer.NotLocal | FileAttributes.Directory)) != 0)
            throw new IOException(ReviewText.Format("ErrFileChangedDuringRead"));
        return hash;
    }

    private static (string Source, string Destination) Paths(string root, MoveIntent intent)
    {
        if (!root.Equals(intent.Root, Organizer.PathComparison) ||
            string.IsNullOrWhiteSpace(intent.Name) || intent.Name != Path.GetFileName(intent.Name) ||
            intent.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            intent.Name.Contains(':') || intent.Name is "." or ".." ||
            Organizer.Category(intent.Name) is not { } category || category != intent.Category ||
            intent.Length < 0 || intent.Sha256 is null || intent.Sha256.Length != 64 ||
            !intent.Sha256.All(Uri.IsHexDigit))
            throw new IOException(ReviewText.Format("ErrInvalidJournalEntry"));
        if (intent.Target is { } target)
            return (Path.Combine(root, intent.Name), InvoiceFiling.TargetPath(root, target, intent.Name));
        string directory = Path.Combine(root, category);
        if (Organizer.UnsafeDirectory(directory)) throw new IOException(ReviewText.Format("ErrUnsafeDestinationFolder"));
        return (Path.Combine(root, intent.Name), Path.Combine(directory, intent.Name));
    }

    private static MoveIntent Prepare(string root, PlannedMove item)
    {
        if (item.Conflict) throw new IOException(ReviewText.Format("ErrConflictInPreviewSkipped"));
        string name = Path.GetFileName(item.Source);
        string category = Organizer.Category(name) ?? throw new IOException(ReviewText.Format("ErrUnsupportedFileType"));
        string relative = Path.GetRelativePath(root, Path.GetFullPath(item.Destination));
        string? target = relative.Equals(Path.Combine(category, name), Organizer.PathComparison) ? null : relative;
        var intent = new MoveIntent(root, name, category, item.Length, item.LastWriteUtc, new string('0', 64), target);
        var paths = Paths(root, intent);
        if (!paths.Source.Equals(Path.GetFullPath(item.Source), Organizer.PathComparison) ||
            !paths.Destination.Equals(Path.GetFullPath(item.Destination), Organizer.PathComparison))
            throw new IOException(ReviewText.Format("ErrMoveIsOutsideSelectedFolderOr"));
        if (Exists(paths.Destination)) throw new IOException(ReviewText.Format("ErrDestinationAlreadyExists"));
        return intent with { Sha256 = Fingerprint(paths.Source, item.Length, item.LastWriteUtc) };
    }

    private static bool Matches(string path, MoveIntent intent) =>
        Fingerprint(path, intent.Length, intent.LastWriteUtc).Equals(intent.Sha256, StringComparison.Ordinal);

    public IReadOnlyList<MoveResult> Apply(MovePlan plan)
    {
        string root = Organizer.ValidRoot(plan.Root);
        string store = Store(root);
        using var gate = Lock(store);
        string? latest = Latest(store);
        if (latest is not null && !Finished(latest))
            throw new IOException(ReviewText.Format("ErrAnInterruptedBatchNeedsRecoveryReview"));
        string id = DateTime.UtcNow.Ticks.ToString("D19", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N");
        if (latest is not null && string.CompareOrdinal(id, Path.GetFileName(latest)) <= 0)
            throw new IOException(ReviewText.Format("ErrSystemClockMovedBackwardsReviewJournal"));
        string batch = Path.Combine(store, id);
        Directory.CreateDirectory(batch);
        Organizer.ValidRoot(batch);
        var results = new List<MoveResult>();
        int index = 0;
        foreach (var item in plan.Items)
        {
            string name = Path.GetFileName(item.Source);
            MoveIntent intent;
            try
            {
                Organizer.ValidRoot(root);
                intent = Prepare(root, item);
            }
            catch (Exception ex) when (ExpectedFailure(ex))
            { results.Add(new(name, false, ex.Message)); continue; }

            // Journal failures are not caught as ordinary skipped files: no subsequent move
            // may occur after a journal persistence failure.
            Persist(batch, ++index, intent);
            checkpoint?.Invoke(JournalBoundary.IntentPersisted);
            try
            {
                Organizer.ValidRoot(root);
                var paths = Paths(root, intent);
                Directory.CreateDirectory(Path.GetDirectoryName(paths.Destination)!);
                paths = Paths(root, intent);
                if (Exists(paths.Destination) || !Matches(paths.Source, intent))
                    throw new IOException(ReviewText.Format("ErrFileOrDestinationChangedAfterPreview"));
                File.Move(paths.Source, paths.Destination, overwrite: false);
            }
            catch (Exception ex) when (ExpectedFailure(ex))
            { results.Add(new(name, false, ex.Message)); continue; }
            checkpoint?.Invoke(JournalBoundary.FileMoved);
            results.Add(new(name, true, intent.Target ?? intent.Category));
        }
        MarkFinished(batch);
        return results.AsReadOnly();
    }

    private static IReadOnlyList<MoveIntent> ReadIntents(string batch)
    {
        var entries = new List<MoveIntent>();
        foreach (string path in Directory.EnumerateFiles(batch, "*.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException(ReviewText.Format("ErrLinkedJournalEntry"));
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > 64_000) throw new IOException(ReviewText.Format("ErrJournalEntryExceedsLimit"));
            try
            {
                var intent = JsonSerializer.Deserialize(stream, JournalJsonContext.Default.MoveIntent)
                    ?? throw new IOException(ReviewText.Format("ErrEmptyJournalEntry"));
                entries.Add(intent);
            }
            catch (JsonException ex) { throw new IOException(ReviewText.Format("ErrCorruptJournalNoRecoveryFilesChanged"), ex); }
        }
        return entries.AsReadOnly();
    }

    private static RecoveryEntry Inspect(string root, MoveIntent intent)
    {
        try
        {
            Organizer.ValidRoot(root);
            var paths = Paths(root, intent);
            bool source = Exists(paths.Source), destination = Exists(paths.Destination);
            string relative = Path.GetRelativePath(root, paths.Destination);
            if (source && !destination && Matches(paths.Source, intent))
                return new(intent.Name, relative, RecoveryState.OriginalPresent, ReviewText.Format("RecoveryOriginalIsPresentAndVerified"));
            if (!source && destination && Matches(paths.Destination, intent))
                return new(intent.Name, relative, RecoveryState.Moved, ReviewText.Format("RecoveryDestinationMatchesJournalOriginalPathIs"));
            return new(intent.Name, relative, RecoveryState.NeedsReview,
                source && destination ? ReviewText.Format("RecoveryBothPathsExistNothingWillBe") : ReviewText.Format("RecoveryMissingOrChangedFileReviewManually"));
        }
        catch (Exception ex) when (ExpectedFailure(ex))
        { return new(intent.Name, intent.Category, RecoveryState.NeedsReview, ex.Message); }
    }

    private static RecoveryBatch Review(string root, string batch, IReadOnlyList<MoveIntent> intents) =>
        new(Path.GetFileName(batch), Finished(batch), intents.Select(i => Inspect(root, i)).ToArray());

    public RecoveryBatch? InspectLatest(string folder)
    {
        string root = Organizer.ValidRoot(folder);
        string store = Store(root);
        using var gate = Lock(store);
        string? batch = Latest(store);
        return batch is null ? null : Review(root, batch, ReadIntents(batch));
    }

    /// <summary>How many earlier batches recovery looks through; older history stays on disk but is not offered.</summary>
    public const int RecoverableHistory = 50;

    private static string[] Batches(string store)
    {
        _ = Latest(store); // validates every batch folder name
        return Directory.EnumerateDirectories(store).OrderByDescending(p => p, StringComparer.Ordinal).ToArray();
    }

    /// <summary>
    /// The batch that recovery should offer next: an interrupted latest batch first; otherwise the newest finished batch
    /// that still has files to restore, so repeated recovery steps back one batch at a time (newest first).
    /// Returns the latest batch when nothing is left to restore, and null when nothing was ever recorded.
    /// </summary>
    public RecoveryBatch? InspectRecoverable(string folder)
    {
        string root = Organizer.ValidRoot(folder);
        string store = Store(root);
        using var gate = Lock(store);
        var batches = Batches(store);
        if (batches.Length == 0) return null;
        if (!Finished(batches[0])) return Review(root, batches[0], ReadIntents(batches[0]));
        foreach (string batch in batches.Take(RecoverableHistory))
        {
            var review = Review(root, batch, ReadIntents(batch));
            if (review.CanRestore > 0) return review;
        }
        return Review(root, batches[0], ReadIntents(batches[0]));
    }

    /// <summary>
    /// Undoes one batch. An older batch is undone only when every newer batch is finished and has nothing left to
    /// restore, so batches are always undone newest first. Same per-file rules as <see cref="UndoLatest"/>.
    /// </summary>
    public RecoveryBatch UndoBatch(string folder, string approvedBatchId)
    {
        string root = Organizer.ValidRoot(folder);
        string store = Store(root);
        using var gate = Lock(store);
        var batches = Batches(store);
        int at = Array.FindIndex(batches, b => string.Equals(Path.GetFileName(b), approvedBatchId, StringComparison.Ordinal));
        if (at < 0 || at >= RecoverableHistory) throw new IOException(ReviewText.Format("ErrJournalChangedInspectRecoveryAgain"));
        foreach (string newer in batches.Take(at))
            if (!Finished(newer) || Review(root, newer, ReadIntents(newer)).CanRestore > 0)
                throw new IOException(ReviewText.Format("ErrANewerBatchStillHasFiles"));
        return Restore(root, batches[at]);
    }

    public RecoveryBatch UndoLatest(string folder, string approvedBatchId)
    {
        string root = Organizer.ValidRoot(folder);
        string store = Store(root);
        using var gate = Lock(store);
        string batch = Latest(store) ?? throw new IOException(ReviewText.Format("ErrNoBatchToRecover"));
        if (!string.Equals(Path.GetFileName(batch), approvedBatchId, StringComparison.Ordinal))
            throw new IOException(ReviewText.Format("ErrJournalChangedInspectTheLatestBatch"));
        return Restore(root, batch);
    }

    private RecoveryBatch Restore(string root, string batch)
    {
        var intents = ReadIntents(batch);
        // No auto-delete, no overwrite. Reverse order; a repeated undo is idempotent
        // for unchanged paths. Changed, ambiguous or missing data stays untouched.
        foreach (var intent in intents.Reverse())
        {
            if (Inspect(root, intent).State != RecoveryState.Moved) continue;
            try
            {
                var paths = Paths(root, intent);
                File.Move(paths.Destination, paths.Source, overwrite: false);
            }
            catch (Exception ex) when (ExpectedFailure(ex))
            { continue; }
            checkpoint?.Invoke(JournalBoundary.FileRestored);
        }
        var report = Review(root, batch, intents);
        if (report.CanRestore == 0 && report.NeedsReview == 0)
            MarkFinished(batch);
        return Review(root, batch, intents);
    }
}
