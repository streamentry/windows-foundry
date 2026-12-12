using DesktopOrganizer.Core;
using Xunit;

namespace DesktopOrganizer.Tests;
public sealed class LogicTests : IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"foundry-shortcuts-"+Guid.NewGuid().ToString("N"));
    private readonly string src,dst;
    public LogicTests() { src=Directory.CreateDirectory(Path.Combine(root,"src")).FullName; dst=Directory.CreateDirectory(Path.Combine(root,"dst")).FullName; }
    [Fact]
    public void CopiesOnlyShortcutsAndPreservesOriginal()
    {
        File.WriteAllText(Path.Combine(src,"a.url"),"shortcut"); File.WriteAllText(Path.Combine(src,"data.txt"),"data");
        var plan=ShortcutBackup.Preview(src,dst); Assert.Single(plan.Items); Assert.Empty(Directory.GetFiles(dst));
        Assert.True(Assert.Single(ShortcutBackup.Apply(plan)).Copied);
        Assert.Equal("shortcut",File.ReadAllText(Path.Combine(dst,"a.url")));
        Assert.Equal("shortcut",File.ReadAllText(Path.Combine(src,"a.url")));
    }
    [Fact]
    public void NoOverwriteAfterPreview()
    {
        File.WriteAllText(Path.Combine(src,"a.lnk"),"source"); var plan=ShortcutBackup.Preview(src,dst);
        File.WriteAllText(Path.Combine(dst,"a.lnk"),"existing");
        Assert.False(Assert.Single(ShortcutBackup.Apply(plan)).Copied);
        Assert.Equal("existing",File.ReadAllText(Path.Combine(dst,"a.lnk")));
    }
    [Fact]
    public void RefusesModifiedSource()
    {
        string path=Path.Combine(src,"a.lnk"); File.WriteAllText(path,"a"); var plan=ShortcutBackup.Preview(src,dst); File.WriteAllText(path,"b");
        Assert.False(Assert.Single(ShortcutBackup.Apply(plan)).Copied); Assert.Empty(Directory.GetFiles(dst));
    }
    public void Dispose()=>Directory.Delete(root,true);
}
