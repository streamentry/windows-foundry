using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

public sealed class LogicTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "foundry-organizer-" + Guid.NewGuid().ToString("N"));
    private readonly string journal = Path.Combine(Path.GetTempPath(), "foundry-journal-" + Guid.NewGuid().ToString("N"));
    public LogicTests() => Directory.CreateDirectory(root);
    private string Write(string name, string content = "test")
    {
        string path = Path.Combine(root, name);
        File.WriteAllText(path, content);
        return path;
    }
    [Fact]
    public void PreviewDoesNotChangeFilesAndOnlyPlansKnownTypes()
    {
        Write("photo.JPG");
        Write("run.exe");
        Directory.CreateDirectory(Path.Combine(root, "nested"));
        Write("nested/inside.pdf");
        var item = Assert.Single(Organizer.Preview(root).Items);
        Assert.Equal("photo.JPG", Path.GetFileName(item.Source));
        Assert.Equal(Path.Combine(root, "Images", "photo.JPG"), item.Destination);
        Assert.True(File.Exists(item.Source));
        Assert.False(Directory.Exists(Path.Combine(root, "Images")));
    }
    [Fact]
    public void MovesWithoutDeletingContent()
    {
        Write("note.txt", "keep me");
        Assert.True(Assert.Single(new MoveJournal(journal).Apply(Organizer.Preview(root))).Moved);
        Assert.Equal("keep me", File.ReadAllText(Path.Combine(root, "Documents", "note.txt")));
        Assert.False(File.Exists(Path.Combine(root, "note.txt")));
    }
    [Fact]
    public void RefusesConflictCreatedAfterPreview()
    {
        string source = Write("note.txt", "source");
        var plan = Organizer.Preview(root);
        Directory.CreateDirectory(Path.Combine(root, "Documents"));
        string target = Write("Documents/note.txt", "existing");
        Assert.False(Assert.Single(new MoveJournal(journal).Apply(plan)).Moved);
        Assert.Equal("source", File.ReadAllText(source));
        Assert.Equal("existing", File.ReadAllText(target));
    }
    [Fact]
    public void RefusesChangedSource()
    {
        string source = Write("note.txt");
        var plan = Organizer.Preview(root);
        File.AppendAllText(source, "changed");
        Assert.False(Assert.Single(new MoveJournal(journal).Apply(plan)).Moved);
        Assert.True(File.Exists(source));
    }
    [Fact]
    public void RejectsDriveRoot() => Assert.Throws<ArgumentException>(() => Organizer.Preview(Path.GetPathRoot(root)!));
    public void Dispose()
    {
        Directory.Delete(root, recursive: true);
        if (Directory.Exists(journal)) Directory.Delete(journal, recursive: true);
    }
}
