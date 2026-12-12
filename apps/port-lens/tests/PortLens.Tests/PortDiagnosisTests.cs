using PortLens.Core;
using Xunit;

namespace PortLens.Tests;

public class PortDiagnosisTests
{
    [Fact]
    public void RecognizesWildcardListenerButDoesNotProveConnectivity()
    {
        var result = PortDiagnosis.Analyze([new("TCP","0.0.0.0:3000","0.0.0.0:0","LISTENING",42,3000)], "TCP", "127.0.0.1", 3000, true);
        Assert.Contains("listener was observed", result.Summary);
        Assert.Contains("not proven", result.Summary);
    }
    [Fact]
    public void OtherFamilyDoesNotProveConflict()
    {
        var result = PortDiagnosis.Analyze([new("TCP","[::]:3000","[::]:0","LISTENING",42,3000)], "TCP", "127.0.0.1", 3000, false);
        Assert.Contains("does not prove", result.Summary);
        Assert.Contains(result.Limits, x => x.Contains("dual-stack"));
    }
    [Fact]
    public void UnknownIsNotReportedAsAvailable()
        => Assert.Contains("does not prove", PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 3000, false).Summary);
    [Fact]
    public void RejectsRemoteProbe() => Assert.Throws<ArgumentException>(() => PortDiagnosis.Analyze([], "TCP", "8.8.8.8", 443, true));
}
