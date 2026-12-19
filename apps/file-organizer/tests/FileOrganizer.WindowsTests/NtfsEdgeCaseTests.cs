using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

/// <summary>
/// Release checklist item 2.3 (docs/releases/file-organizer.md): junction and permission-denied cases on real NTFS,
/// not simulated exceptions. Each case checks that no file is lost, overwritten or written through a link, that the
/// failure is reported per file, and that the journal's recovery view tells the truth afterwards.
/// Disk-full and cloud-placeholder cases are not covered here.
/// </summary>
public sealed class NtfsEdgeCaseTests : IDisposable
{
    private readonly string sandbox = Directory.CreateTempSubdirectory("invoice-ntfs-").FullName;
    private readonly List<(string Path, FileSystemAccessRule Rule, bool Directory)> denials = [];
    private readonly List<string> junctions = [];
    private string Inbox => Path.Combine(sandbox, "inbox");
    private string Store => Path.Combine(sandbox, "journal");
    private string Source => Path.Combine(Inbox, "note.txt");
    private string Destination => Path.Combine(Inbox, "Documents", "note.txt");

    public NtfsEdgeCaseTests()
    {
        Directory.CreateDirectory(Inbox);
        File.WriteAllText(Source, "original");
    }

    public void Dispose()
    {
        foreach (var (path, rule, directory) in denials) Allow(path, rule, directory);
        foreach (string link in junctions) if (Directory.Exists(link)) Directory.Delete(link);
        try { Directory.Delete(sandbox, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private static void Junction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, process.StandardError.ReadToEnd());
        Assert.True((File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0);
    }

    private void Deny(string path, FileSystemRights rights)
    {
        var user = WindowsIdentity.GetCurrent().User!;
        bool directory = Directory.Exists(path);
        var rule = new FileSystemAccessRule(user, rights, AccessControlType.Deny);
        if (directory)
        {
            var info = new DirectoryInfo(path);
            var acl = info.GetAccessControl();
            acl.AddAccessRule(rule);
            info.SetAccessControl(acl);
        }
        else
        {
            var info = new FileInfo(path);
            var acl = info.GetAccessControl();
            acl.AddAccessRule(rule);
            info.SetAccessControl(acl);
        }
        denials.Add((path, rule, directory));
    }

    private static void Allow(string path, FileSystemAccessRule rule, bool directory)
    {
        if (directory)
        {
            var info = new DirectoryInfo(path);
            if (!info.Exists) return;
            var acl = info.GetAccessControl();
            acl.RemoveAccessRuleSpecific(rule);
            info.SetAccessControl(acl);
        }
        else
        {
            var info = new FileInfo(path);
            if (!info.Exists) return;
            var acl = info.GetAccessControl();
            acl.RemoveAccessRuleSpecific(rule);
            info.SetAccessControl(acl);
        }
    }

    private void Lift(string path)
    {
        foreach (var denial in denials.Where(d => d.Path == path).ToArray())
        {
            Allow(denial.Path, denial.Rule, denial.Directory);
            denials.Remove(denial);
        }
    }

    [Fact]
    public void JunctionedCategoryFolderIsAConflictAndNothingIsWrittenThroughIt()
    {
        string elsewhere = Directory.CreateDirectory(Path.Combine(sandbox, "elsewhere")).FullName;
        string category = Path.Combine(Inbox, "Documents");
        Junction(category, elsewhere);
        junctions.Add(category);

        var plan = Organizer.Preview(Inbox);
        Assert.True(Assert.Single(plan.Items).Conflict);

        var result = Assert.Single(new MoveJournal(Store).Apply(plan));
        Assert.False(result.Moved);
        Assert.Equal("original", File.ReadAllText(Source));
        Assert.Empty(Directory.EnumerateFileSystemEntries(elsewhere));
    }

    [Fact]
    public void JunctionCreatedAfterPreviewStopsTheMove()
    {
        var plan = Organizer.Preview(Inbox);
        Assert.False(Assert.Single(plan.Items).Conflict);
        string elsewhere = Directory.CreateDirectory(Path.Combine(sandbox, "elsewhere")).FullName;
        string category = Path.Combine(Inbox, "Documents");
        Junction(category, elsewhere);
        junctions.Add(category);

        var result = Assert.Single(new MoveJournal(Store).Apply(plan));
        Assert.False(result.Moved);
        Assert.Equal("original", File.ReadAllText(Source));
        Assert.Empty(Directory.EnumerateFileSystemEntries(elsewhere));
    }

    [Fact]
    public void FolderReachedThroughAJunctionIsRejected()
    {
        string link = Path.Combine(sandbox, "inbox-link");
        Junction(link, Inbox);
        junctions.Add(link);

        Assert.Throws<IOException>(() => Organizer.Preview(link));
        Assert.Throws<IOException>(() => new MoveJournal(Store).InspectLatest(link));
        Assert.Equal("original", File.ReadAllText(Source));
    }

    [Fact]
    public void UnreadableSourceIsSkippedAndReported()
    {
        var plan = Organizer.Preview(Inbox);
        Deny(Source, FileSystemRights.ReadData);

        var result = Assert.Single(new MoveJournal(Store).Apply(plan));
        Assert.False(result.Moved);
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
        Lift(Source);
        Assert.Equal("original", File.ReadAllText(Source));
        Assert.False(File.Exists(Destination));

        // The batch finished, so the next batch is not blocked by a recovery review.
        var batch = new MoveJournal(Store).InspectLatest(Inbox)!;
        Assert.True(batch.Finished);
        Assert.Equal(0, batch.CanRestore);
    }

    [Fact]
    public void SourceThatCannotBeMovedStaysAndRecoverySaysOriginalIsPresent()
    {
        var plan = Organizer.Preview(Inbox);
        // A rename needs Delete on the file or Delete-child on its folder; deny both.
        Deny(Source, FileSystemRights.Delete);
        Deny(Inbox, FileSystemRights.DeleteSubdirectoriesAndFiles);

        var result = Assert.Single(new MoveJournal(Store).Apply(plan));
        Assert.False(result.Moved);
        Assert.Equal("original", File.ReadAllText(Source));
        Assert.False(File.Exists(Destination));

        Lift(Source);
        Lift(Inbox);
        var batch = new MoveJournal(Store).InspectLatest(Inbox)!;
        Assert.True(batch.Finished);
        Assert.Equal(RecoveryState.OriginalPresent, Assert.Single(batch.Entries).State);

        // Once access is back, the same file moves normally.
        Assert.True(Assert.Single(new MoveJournal(Store).Apply(Organizer.Preview(Inbox))).Moved);
        Assert.Equal("original", File.ReadAllText(Destination));
    }

    [Fact]
    public void FileOpenInAnotherAppIsSkippedAndMovesLater()
    {
        var plan = Organizer.Preview(Inbox);
        var journal = new MoveJournal(Store);
        // A viewer that reads the invoice but does not share delete access, as many PDF readers do.
        using (new FileStream(Source, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var result = Assert.Single(journal.Apply(plan));
            Assert.False(result.Moved);
            Assert.False(string.IsNullOrWhiteSpace(result.Message));
            Assert.False(File.Exists(Destination));
        }
        Assert.Equal(RecoveryState.OriginalPresent, Assert.Single(journal.InspectLatest(Inbox)!.Entries).State);
        Assert.True(Assert.Single(journal.Apply(Organizer.Preview(Inbox))).Moved);
        Assert.Equal("original", File.ReadAllText(Destination));
    }

    [Fact]
    public void UndoWhileTheMovedFileIsOpenWaitsWithoutLosingIt()
    {
        var journal = new MoveJournal(Store);
        Assert.True(Assert.Single(journal.Apply(Organizer.Preview(Inbox))).Moved);
        string id = journal.InspectLatest(Inbox)!.Id;
        using (new FileStream(Destination, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var blocked = journal.UndoLatest(Inbox, id);
            Assert.Equal(1, blocked.CanRestore);
            Assert.False(File.Exists(Source));
        }
        Assert.Equal(0, journal.UndoLatest(Inbox, id).CanRestore);
        Assert.Equal("original", File.ReadAllText(Source));
    }

    [Fact]
    public void LockedCategoryFolderLeavesTheSourceInPlace()
    {
        string category = Directory.CreateDirectory(Path.Combine(Inbox, "Documents")).FullName;
        Deny(category, FileSystemRights.WriteData); // WriteData on a folder = create files in it

        var result = Assert.Single(new MoveJournal(Store).Apply(Organizer.Preview(Inbox)));
        Assert.False(result.Moved);
        Assert.Equal("original", File.ReadAllText(Source));
        Lift(category);
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public void UndoBlockedByPermissionsKeepsTheFileRestorableUntilAccessReturns()
    {
        var journal = new MoveJournal(Store);
        Assert.True(Assert.Single(journal.Apply(Organizer.Preview(Inbox))).Moved);
        string id = journal.InspectLatest(Inbox)!.Id;
        string category = Path.GetDirectoryName(Destination)!;
        Deny(Destination, FileSystemRights.Delete);
        Deny(category, FileSystemRights.DeleteSubdirectoriesAndFiles);

        var blocked = journal.UndoLatest(Inbox, id);
        Assert.Equal(1, blocked.CanRestore);
        Assert.False(File.Exists(Source));
        Lift(Destination);
        Lift(category);
        Assert.Equal("original", File.ReadAllText(Destination));

        var done = journal.UndoLatest(Inbox, id);
        Assert.Equal(0, done.CanRestore);
        Assert.Equal(RecoveryState.OriginalPresent, Assert.Single(done.Entries).State);
        Assert.Equal("original", File.ReadAllText(Source));
    }

    [Fact]
    public void ReadOnlyFileMovesAndRestoresWithItsAttribute()
    {
        File.SetAttributes(Source, FileAttributes.ReadOnly);
        try
        {
            var journal = new MoveJournal(Store);
            Assert.True(Assert.Single(journal.Apply(Organizer.Preview(Inbox))).Moved);
            Assert.True(File.GetAttributes(Destination).HasFlag(FileAttributes.ReadOnly));

            Assert.Equal(0, journal.UndoLatest(Inbox, journal.InspectLatest(Inbox)!.Id).CanRestore);
            Assert.True(File.GetAttributes(Source).HasFlag(FileAttributes.ReadOnly));
            Assert.Equal("original", File.ReadAllText(Source));
        }
        finally
        {
            foreach (string path in new[] { Source, Destination })
                if (File.Exists(path)) File.SetAttributes(path, FileAttributes.Normal);
        }
    }
}
