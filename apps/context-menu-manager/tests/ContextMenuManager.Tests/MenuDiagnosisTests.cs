using ContextMenuManager.Core;
using Xunit;

namespace ContextMenuManager.Tests;

public class MenuDiagnosisTests
{
    [Fact]
    public void WarmMedianDropsTheColdFirstBuild()
    {
        // measured shape: first build loads every handler (1454 ms), later builds settle (~1010-1030 ms)
        Assert.Equal(1029.8, MenuDiagnosis.WarmMedian([1454.3, 1223.0, 1029.8, 1010.3]));
        Assert.Equal(45, MenuDiagnosis.WarmMedian([500, 40, 50, 45, 44, 47]), 1);
        Assert.Throws<ArgumentException>(() => MenuDiagnosis.WarmMedian([1, 2]));
    }

    [Fact]
    public void FileClassesFollowTheShellMergeOrder()
    {
        Assert.Equal(["*", "AllFilesystemObjects", ".txt", @"SystemFileAssociations\.txt", "Applications\u002Enotepad", "txtfile", @"SystemFileAssociations\text"],
            MenuDiagnosis.FileClasses(".txt", "txtfile", "Applications\u002Enotepad", "text").Select(c => c.Replace("Applications.notepad", "Applications\u002Enotepad")));
        Assert.Equal(["*", "AllFilesystemObjects", ".abc", @"SystemFileAssociations\.abc"], MenuDiagnosis.FileClasses(".abc", null, null, null));
        Assert.Equal(4 + 1, MenuDiagnosis.FileClasses(".abc", "same", "same", null).Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("txt")]
    [InlineData(@".a\b")]
    [InlineData(".this-extension-is-far-too-long-to-be-real")]
    public void FileClassesRejectOddExtensions(string extension) =>
        Assert.Throws<ArgumentException>(() => MenuDiagnosis.FileClasses(extension, null, null, null));

    [Fact]
    public void ProgIdsThatCouldEscapeTheClassKeyAreIgnored() =>
        Assert.DoesNotContain(MenuDiagnosis.FileClasses(".txt", @"..\..\Software", "a/b", @"x\y"), c => c.Contains(".."));

    [Fact]
    public void CandidatesAreDistinctAndSkipHandlersAlreadyBlocked()
    {
        var a = new HandlerCandidate("*", "A", "{6f1b4c2a-3d5e-4b7a-9c11-57a1e0f0d001}");
        var aAgain = new HandlerCandidate(".wfslowtest", "A2", "{6F1B4C2A-3D5E-4B7A-9C11-57A1E0F0D001}");
        var b = new HandlerCandidate("*", "B", "{6F1B4C2A-3D5E-4B7A-9C11-57A1E0F0D002}");
        var broken = new HandlerCandidate("*", "Broken", "not-a-clsid");
        var result = MenuDiagnosis.Candidates([a, aAgain, b, broken], new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "{6F1B4C2A-3D5E-4B7A-9C11-57A1E0F0D002}" });
        var only = Assert.Single(result);
        Assert.Equal("{6F1B4C2A-3D5E-4B7A-9C11-57A1E0F0D001}", only.Clsid);
    }

    [Fact]
    public void SlowMeansBlockingSavesAtLeastTheThreshold()
    {
        var h = new HandlerCandidate("*", "A", "{6F1B4C2A-3D5E-4B7A-9C11-57A1E0F0D001}");
        Assert.True(MenuDiagnosis.Effect(h, 1010, 300).Slow);
        Assert.False(MenuDiagnosis.Effect(h, 1010, 950).Slow);
        Assert.Equal(0, MenuDiagnosis.Effect(h, 50, 60).AddedMs); // noise never counts as negative cost
    }

    [Fact]
    public void OnlyThisAppsOwnBlockedEntriesAreRemoved()
    {
        var values = new Dictionary<string, string?>
        {
            ["{A}"] = MenuDiagnosis.TestMarker,
            ["{B}"] = "Set by an administrator",
            ["{C}"] = MenuDiagnosis.OffMarker,
            ["{D}"] = null,
        };
        Assert.Equal(["{A}"], MenuDiagnosis.OwnEntries(values, MenuDiagnosis.TestMarker));
        Assert.Equal(["{C}"], MenuDiagnosis.OwnEntries(values, MenuDiagnosis.OffMarker));
    }

    [Fact]
    public void HelperOutputIsParsedStrictly()
    {
        Assert.Equal([1454.3, 1223.0], MenuDiagnosis.ParseTimings("1454.3\r\n1223.0\r\n"));
        Assert.Throws<FormatException>(() => MenuDiagnosis.ParseTimings("1454,3\n"));
        Assert.Throws<FormatException>(() => MenuDiagnosis.ParseTimings("-5\n"));
    }
}
