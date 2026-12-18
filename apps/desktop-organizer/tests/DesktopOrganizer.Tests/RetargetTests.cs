using DesktopOrganizer.Core;
using Xunit;

namespace DesktopOrganizer.Tests;

public class RetargetTests
{
    private static readonly StringComparer Ci = StringComparer.OrdinalIgnoreCase;

    private static MigrationContext Fs(params string[] files)
    {
        var fileSet = new HashSet<string>(files, Ci);
        var dirs = new HashSet<string>(Ci);
        foreach (string f in files) for (string? d = Path.GetDirectoryName(f); d is not null; d = Path.GetDirectoryName(d)) dirs.Add(d);
        return new(@"C:\Users\old", @"C:\Users\new", [@"C:\", @"D:\"], fileSet.Contains, dirs.Contains,
            d => dirs.Where(x => Ci.Equals(Path.GetDirectoryName(x), d)).ToArray());
    }

    private static RepairPlan Plan(string target, MigrationContext c, string wd = "") => Retarget.Plan(new("a.lnk", target, wd), c);

    [Fact]
    public void ExistingTargetsAreLeftAlone() => Assert.Equal(RepairState.Ok, Plan(@"C:\Tools\x.exe", Fs(@"C:\Tools\x.exe")).State);

    [Theory]
    [InlineData(@"C:\Users\old\Documents\plan.xlsx", @"C:\Users\new\Documents\plan.xlsx", "home folder")]
    [InlineData(@"C:\Users\old\Documents\plan.xlsx", @"C:\Users\new\OneDrive - Contoso\Documents\plan.xlsx", "home folder + OneDrive folder")]
    [InlineData(@"C:\Users\new\OneDrive\Desktop\notes.txt", @"C:\Users\new\Desktop\notes.txt", "OneDrive folder")]
    [InlineData(@"C:\Program Files\Vendor\app.exe", @"C:\Program Files (x86)\Vendor\app.exe", "Program Files (x86)")]
    [InlineData(@"E:\Projects\site\index.html", @"D:\Projects\site\index.html", "drive letter")]
    [InlineData(@"C:\Tools\Viewer 2.1\viewer.exe", @"C:\Tools\Viewer 2.4\viewer.exe", "other version folder")]
    [InlineData(@"C:\Users\old\AppData\Local\Tool-1.9.0\tool.exe", @"C:\Users\new\AppData\Local\Tool-1.10.2\tool.exe", "home folder + other version folder")]
    public void OneCandidateIsRepairedWithItsRules(string old, string expected, string rule)
    {
        var r = Plan(old, Fs(expected));
        Assert.Equal((RepairState.Repaired, expected, rule), (r.State, r.NewTarget, r.Rule));
    }

    [Fact]
    public void SeveralCandidatesAreAmbiguousNotGuessed()
    {
        var r = Plan(@"C:\Tools\Viewer 2.1\viewer.exe", Fs(@"C:\Tools\Viewer 2.4\viewer.exe", @"C:\Tools\Viewer 3.0\viewer.exe"));
        Assert.Equal(RepairState.Ambiguous, r.State);
        Assert.Null(r.NewTarget);
        Assert.Equal(2, r.Candidates.Count);
    }

    [Fact]
    public void NothingFoundIsMissingAndDifferentNamesAreNotMatched()
    {
        Assert.Equal(RepairState.Missing, Plan(@"C:\Tools\Viewer 2.1\viewer.exe", Fs(@"C:\Tools\Viewer 2.4\other.exe", @"C:\Tools\Editor 2.4\viewer.exe")).State);
    }

    [Fact]
    public void NumberedFoldersThatAreNotVersionsAreNotMatched()
    {
        // p0 and p1, Viewer0 and Viewer7 are different things; only the dotted version may change.
        Assert.Equal(RepairState.Missing, Plan(@"C:\Work\Projects\p0\report.docx", Fs(@"C:\Work\Projects\p1\report.docx")).State);
        var r = Plan(@"C:\Tools\Viewer0 2.1\viewer.exe", Fs(@"C:\Tools\Viewer0 2.4\viewer.exe", @"C:\Tools\Viewer7 2.4\viewer.exe"));
        Assert.Equal((RepairState.Repaired, @"C:\Tools\Viewer0 2.4\viewer.exe"), (r.State, r.NewTarget));
    }

    [Theory]
    [InlineData(@"\\server\share\a.docx")]
    [InlineData("")]
    [InlineData("shell:AppsFolder")]
    public void NetworkAndShellTargetsAreUnsupported(string target) => Assert.Equal(RepairState.Unsupported, Plan(target, Fs()).State);

    [Fact]
    public void WorkingFolderFollowsTheTarget()
    {
        var r = Plan(@"C:\Users\old\Tools\run.cmd", Fs(@"C:\Users\new\Tools\run.cmd"), @"C:\Users\old\Tools");
        Assert.Equal(@"C:\Users\new\Tools", r.NewWorkingDirectory);
    }

    [Fact]
    public void OldHomeIsGuessedFromTheMostCommonProfile() =>
        Assert.Equal(@"C:\Users\ann", Retarget.GuessOldHome([@"C:\Users\ann\a.txt", @"C:\Users\ann\b\c.txt", @"C:\Users\bob\x.txt", @"D:\y.txt"]));
}
