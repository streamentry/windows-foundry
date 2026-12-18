using System.Net.Sockets;
using PortLens.Core;
using Xunit;

namespace PortLens.Tests;

public class PortDiagnosisTests
{
    private static readonly Endpoint Wildcard3000 = new("TCP", "0.0.0.0:3000", "0.0.0.0:0", "LISTENING", 42, 3000);

    [Fact]
    public void RecognizesWildcardListenerButDoesNotProveConnectivity()
    {
        var result = PortDiagnosis.Analyze([Wildcard3000], "TCP", "127.0.0.1", 3000, true);
        Assert.Equal(Verdict.ListenerPresent, result.Verdict);
        Assert.Contains("not proven", result.Summary);
    }

    [Fact]
    public void UnknownIsNotReportedAsAvailable()
    {
        var result = PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 3000, false);
        Assert.Equal(Verdict.Unknown, result.Verdict);
        Assert.False(result.IsObserved);
        Assert.Contains(result.Limits, x => x.Contains("Excluded port ranges were not inspected"));
    }

    [Fact]
    public void InspectedEmptyReservationsStillDoNotProveAvailability()
    {
        var result = PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 3000, false, []);
        Assert.Equal(Verdict.NoConflictObserved, result.Verdict);
        Assert.Contains("does not prove", result.Summary);
    }

    [Fact]
    public void ReservedRangeExplains10013WithoutAListener()
    {
        var ranges = ExcludedPortRangeParser.Parse("50000 50059", "TCP", AddressFamily.InterNetwork);
        var result = PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 50005, false, ranges);
        Assert.Equal(Verdict.Reserved, result.Verdict);
        Assert.Contains("10013", result.Summary);
        Assert.Equal(50000, result.Reservation!.Start);
    }

    [Fact]
    public void ListenerWinsOverReservationButBothAreReported()
    {
        var ranges = ExcludedPortRangeParser.Parse("2990 3010", "TCP", AddressFamily.InterNetwork);
        var result = PortDiagnosis.Analyze([Wildcard3000], "TCP", "0.0.0.0", 3000, false, ranges);
        Assert.Equal(Verdict.InUse, result.Verdict);
        Assert.NotNull(result.Reservation);
        Assert.Contains(result.NextChecks, x => x.Contains("reserved range"));
    }

    [Fact]
    public void LocalizedListenerIsRecognizedByZeroForeignPort()
    {
        var row = new Endpoint("TCP", "127.0.0.1:3000", "0.0.0.0:0", "ABHÖREN", 9, 3000);
        Assert.Equal(Verdict.InUse, PortDiagnosis.Analyze([row], "TCP", "127.0.0.1", 3000, false, []).Verdict);
    }

    [Theory]
    [InlineData("0.0.0.0", Verdict.InUse)]
    [InlineData("127.0.0.1", Verdict.Unknown)]
    public void SystemPidPointsToHttpSys(string target, Verdict expected)
    {
        var row = new Endpoint("TCP", "0.0.0.0:80", "0.0.0.0:0", "LISTENING", 4, 80);
        var result = PortDiagnosis.Analyze([row], "TCP", target, 80, false, []);
        Assert.Equal(expected, result.Verdict);
        Assert.Contains("HTTP.sys", result.Summary);
        Assert.Contains(result.NextChecks, x => x.Contains("netsh http show servicestate"));
    }

    [Fact]
    public void SpecificBesideWildcardExplainsBothOutcomes()
    {
        var result = PortDiagnosis.Analyze([Wildcard3000], "TCP", "127.0.0.1", 3000, false, []);
        Assert.Equal(Verdict.Unknown, result.Verdict);
        Assert.Contains("exclusive", result.Summary);
        Assert.Contains(result.NextChecks, x => x.Contains("10013") && x.Contains("If it succeeds"));
    }

    [Fact]
    public void DualModeServerBindWarnsAboutIpv4Side()
    {
        var result = PortDiagnosis.Analyze([Wildcard3000], "TCP", "::", 3000, false, []);
        Assert.Equal(Verdict.Unknown, result.Verdict);
        Assert.Contains("dual-mode", result.Summary);
    }

    [Fact]
    public void ProcessNamesAppearWhenKnown()
    {
        var result = PortDiagnosis.Analyze([Wildcard3000], "TCP", "127.0.0.1", 3000, false, [], new Dictionary<int, string> { [42] = "node" });
        Assert.Contains("PID 42 (node)", result.Summary);
    }

    [Fact]
    public void ReportIsSelfContained()
    {
        var result = PortDiagnosis.Analyze([Wildcard3000], "TCP", "0.0.0.0", 3000, false, []);
        string report = PortDiagnosis.Report(result, new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero), "TCP bind 0.0.0.0:3000");
        Assert.Contains("Verdict: InUse (observed)", report);
        Assert.Contains("TCP 0.0.0.0:3000 -> 0.0.0.0:0 LISTENING PID 42", report);
        Assert.Contains("Next safe checks:", report);
    }

    [Theory]
    [InlineData("TCP", "8.8.8.8", 443, true)]
    [InlineData("TCP", "192.168.1.5", 80, false)]
    [InlineData("UDP", "127.0.0.1", 53, true)]
    [InlineData("TCP", "0.0.0.0", 3000, true)]
    [InlineData("TCP", "127.0.0.1", 0, false)]
    [InlineData("ICMP", "127.0.0.1", 1, false)]
    public void RejectsUnsupportedOrRemoteRequests(string protocol, string target, int port, bool connect) =>
        Assert.Throws<ArgumentException>(() => PortDiagnosis.Analyze([], protocol, target, port, connect));
}

public class ExcludedPortRangeParserTests
{
    [Fact]
    public void ParsesRangesAndAdministeredMarkerIgnoringLocalizedText()
    {
        const string output = """

            Protokoll tcp Portausschlussbereiche

            Startport    Endport
            ----------    --------
                  5357        5357
                 50000       50059     *

            * - Verwaltete Portausschlüsse.
            """;
        var ranges = ExcludedPortRangeParser.Parse(output, "TCP", AddressFamily.InterNetwork);
        Assert.Equal(2, ranges.Count);
        Assert.False(ranges[0].Administered);
        Assert.True(ranges[1].Administered);
        Assert.True(ranges[1].Contains(50059));
        Assert.False(ranges[1].Contains(50060));
    }

    [Fact]
    public void RejectsInvalidRows() =>
        Assert.Empty(ExcludedPortRangeParser.Parse("0 10\n70000 70001\n20 10\n5 6 x\n1 2 3", "UDP", AddressFamily.InterNetworkV6));

    [Fact]
    public void RejectsUnknownProtocol() =>
        Assert.Throws<ArgumentException>(() => ExcludedPortRangeParser.Parse("", "ICMP", AddressFamily.InterNetwork));
}
