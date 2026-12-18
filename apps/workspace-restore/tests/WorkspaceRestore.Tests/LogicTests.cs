using WorkspaceRestore.Core;
using Xunit;

namespace WorkspaceRestore.Tests;
public class LogicTests
{
    [Fact]
    public void RoundTripPreservesNextActionAndResources()
    {
        var c = ProjectCheckpoint.Create("Client A", "Review the contract", ["https://example.com", "https://example.com"]);
        var restored = ProjectCheckpoint.Decode(ProjectCheckpoint.Encode(c));
        Assert.Equal(c.Title, restored.Title);
        Assert.Equal(c.NextAction, restored.NextAction);
        Assert.Equal(c.Resources, restored.Resources);
    }
    [Fact]
    public void NeverTreatsArbitrarySchemeAsWebLink()
    {
        Assert.NotEqual("Web link", ProjectCheckpoint.Inspect("javascript:alert(1)").Kind);
        Assert.Equal("Unsupported", ProjectCheckpoint.Inspect("https://name:secret@example.com").Kind);
        Assert.Equal("Link; not probed", ProjectCheckpoint.Inspect("https://example.com").State);
    }
    [Fact]
    public void RejectsDuplicateJsonFields()
        => Assert.Throws<ArgumentException>(() => ProjectCheckpoint.Decode("""{"version":1,"title":"A","title":"B","nextAction":"","resources":[]}"""));
    [Fact]
    public void DoesNotOverwriteExistingCheckpoint()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, "original");
        try { Assert.Throws<IOException>(() => ProjectCheckpoint.SaveNew(path, ProjectCheckpoint.Create("A", "", []))); Assert.Equal("original", File.ReadAllText(path)); }
        finally { File.Delete(path); }
    }
    [Fact]
    public void AcceptsLinesSeparatedTheWayWinUITextBoxesSeparateThem()
    {
        var c = ProjectCheckpoint.Create("A", "", ProjectCheckpoint.SplitLines("C:\\p\\a\rC:\\p\\b\r\nC:\\p\\c\n"));
        Assert.Equal(["C:\\p\\a", "C:\\p\\b", "C:\\p\\c"], c.Resources);
    }
}
