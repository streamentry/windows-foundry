using LocalSearch.Core;
using Xunit;

namespace LocalSearch.Tests;

public sealed class LogicTests : IDisposable
{
    private readonly string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "foundry-search-" + Guid.NewGuid().ToString("N"))).FullName;
    [Fact]
    public void ReturnsLineEvidenceAndIgnoresOtherFormatsAndNestedFiles()
    {
        File.WriteAllText(Path.Combine(root, "a.txt"), "first\nID-123\nid-123 again");
        File.WriteAllText(Path.Combine(root, "b.pdf"), "ID-123");
        Directory.CreateDirectory(Path.Combine(root, "nested"));
        File.WriteAllText(Path.Combine(root, "nested", "c.txt"), "ID-123");
        var r = EvidenceSearch.Find(root, "id-123");
        Assert.Equal(1, r.Scanned);
        Assert.Equal(new[] { 2, 3 }, r.Hits.Select(h => h.Line));
        Assert.All(r.Hits, h => Assert.Equal("a.txt", h.File));
    }
    [Fact]
    public void ReportsInvalidUtf8RatherThanSilentlyOmitting()
    {
        File.WriteAllBytes(Path.Combine(root, "bad.txt"), [0xff, 0xfe, 0xff]);
        var result = EvidenceSearch.Find(root, "term");
        Assert.Empty(result.Hits);
        Assert.Single(result.Skipped);
    }
    [Fact]
    public void RejectsEmptyQuery() => Assert.Throws<ArgumentException>(() => EvidenceSearch.Find(root, ""));
    public void Dispose() => Directory.Delete(root, true);
}
