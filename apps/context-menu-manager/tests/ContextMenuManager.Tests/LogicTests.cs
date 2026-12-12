using ContextMenuManager.Core;
using Xunit;

namespace ContextMenuManager.Tests;
public class LogicTests
{
    [Fact]
    public void NormalizesOnlyValidHandlerIds()
    {
        Assert.Equal("{00112233-4455-6677-8899-AABBCCDDEEFF}",Inventory.NormalizeHandler("00112233-4455-6677-8899-aabbccddeeff"));
        Assert.Equal("Unresolved",Inventory.NormalizeHandler(@"C:\not-a-clsid.dll"));
    }
    [Fact]
    public void SearchPreservesScopeAndEvidence()
    {
        var a=new ShellEntry("HKCU","Directory","Verb","Example","Example action",@"Software\Classes\Directory\shell\Example","—");
        var b=a with { Scope="HKLM",Name="Other",Label="Different" };
        Assert.Equal(a,Assert.Single(Inventory.Filter([a,b],"HKCU")));
        Assert.Equal(2,Inventory.Filter([a,b],"Directory").Count);
    }
}
