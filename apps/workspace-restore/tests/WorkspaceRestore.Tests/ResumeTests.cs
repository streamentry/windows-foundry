using WorkspaceRestore.Core;
using Xunit;

namespace WorkspaceRestore.Tests;
public class ResumeTests
{
    private static readonly OpenView[] Screen =
    [
        new("CabinetWClass", "alpha - File Explorer"),
        new("CabinetWClass", "C:\\p\\beta"),
        new("Notepad", "notes.txt - Notepad"),
        new("Notepad", "*todo.txt - Notepad"),
        new("Notepad", "plan.txt"),
        new("Notepad", "draft.txt. Unmodified."),
    ];

    [Theory]
    [InlineData("C:\\p\\alpha", "Folder", true)]
    [InlineData("C:\\p\\beta\\", "Folder", true)]
    [InlineData("C:\\p\\gamma", "Folder", false)]
    [InlineData("C:\\p\\notes.txt", "File", true)]
    [InlineData("C:\\p\\todo.txt", "File", true)]
    [InlineData("C:\\p\\plan.txt", "File", true)]
    [InlineData("C:\\p\\draft.txt", "File", true)]
    [InlineData("C:\\p\\draft.txt.bak", "File", false)]
    [InlineData("C:\\p\\other.txt", "File", false)]
    public void RecognisesWhatIsAlreadyOnScreen(string resource, string kind, bool shown) =>
        Assert.Equal(shown, ResumePlanner.IsShown(resource, kind, Screen));

    [Fact]
    public void FolderIsNotMatchedByAnEditorWindowOrTheReverse()
    {
        Assert.False(ResumePlanner.IsShown("C:\\p\\notes.txt", "File", [new("CabinetWClass", "notes.txt")]));
        Assert.False(ResumePlanner.IsShown("C:\\p\\alpha", "Folder", [new("Notepad", "alpha")]));
    }

    [Fact]
    public void PrefixOfAnotherNameIsNotAMatch() =>
        Assert.False(ResumePlanner.IsShown("C:\\p\\alpha", "Folder", [new("CabinetWClass", "alpha-old - File Explorer")]));

    [Fact]
    public void PlanOpensOnlyWhatIsMissingFromScreenAndReportsTheRest()
    {
        var plan = ResumePlanner.Plan(
        [
            new("C:\\p\\alpha", "Present", "Folder"),
            new("C:\\p\\gamma", "Present", "Folder"),
            new("C:\\p\\gone", "Missing, inaccessible or unsupported", "Unknown"),
            new("https://example.com", "Link; not probed", "Web link"),
            new("\\\\server\\share", "Unsupported or not a full local path", "Unsupported"),
        ], Screen);
        Assert.Equal([ResumeStep.AlreadyOpen, ResumeStep.Open, ResumeStep.Missing, ResumeStep.LinkNotVerified, ResumeStep.Unsupported],
            plan.Select(p => p.Step).ToArray());
    }

    [Fact]
    public void SummaryCountsAlreadyOpenAsReady() =>
        Assert.StartsWith("Ready 5 (opened 3, already open 2).", ResumePlanner.Summary(3, 2, 0, 1, 0));
}
