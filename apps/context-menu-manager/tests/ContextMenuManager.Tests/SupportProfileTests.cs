using ContextMenuManager.Core;
using Xunit;

namespace ContextMenuManager.Tests;
public class SupportProfileTests
{
    private static readonly ProfileEntry A=new("HKCU","Directory","Legacy handler","Example","{00112233-4455-6677-8899-AABBCCDDEEFF}");
    [Fact]
    public void RoundTripsAndDetectsDifferencesWithoutRegistryInstructions()
    {
        var baseline=SupportProfile.Decode(SupportProfile.Encode([A]));
        var changed=A with{Handler="Unresolved"};
        var added=A with{Scope="HKLM"};
        var r=SupportProfile.Compare(baseline,[changed,added]);
        Assert.Contains(r,x=>x.State=="Handler differs"&&x.PreviousHandler==A.Handler);
        Assert.Contains(r,x=>x.State=="Observed only");
        Assert.DoesNotContain("RegistryPath",SupportProfile.Encode([A]));
    }
    [Fact]
    public void CaseInsensitiveIdentityAndDuplicateRejection()
    {
        Assert.Empty(SupportProfile.Compare([A],[A with{Name="example"}]));
        Assert.Throws<ArgumentException>(()=>SupportProfile.Encode([A,A with{Name="example"}]));
    }
    [Fact]
    public void MissingObservationDoesNotClaimDeletion()
    {
        var diff=Assert.Single(SupportProfile.Compare([A],[]));
        Assert.Equal("Baseline only (not observed)",diff.State);
    }
    [Fact]
    public void RejectsUnknownFieldsAndUnsupportedClasses()
    {
        Assert.Throws<ArgumentException>(()=>SupportProfile.Decode("""{"version":1,"entries":[],"command":"arbitrary"}"""));
        Assert.Throws<ArgumentException>(()=>SupportProfile.Encode([A with{Class="unsupported"}]));
    }
}
