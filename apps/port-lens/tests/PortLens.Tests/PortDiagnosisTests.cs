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

    private static IReadOnlyList<ExcludedRange> Administered(string rows, string protocol = "TCP", AddressFamily family = AddressFamily.InterNetwork) =>
        ExcludedPortRangeParser.Parse(rows, protocol, family);

    // Measured 2026-12-24 (PRODUCT.md, "Port error 10013"): an ordinary bind to an administered exclusion succeeds.
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("0.0.0.0")]
    public void AdministeredExclusionIsANoteAndNotAReservation(string target)
    {
        var result = PortDiagnosis.Analyze([], "TCP", target, 50005, false, Administered("50000 50059 *"));
        Assert.Equal(Verdict.NoConflictObserved, result.Verdict);
        Assert.Null(result.Reservation);
        Assert.DoesNotContain("10013", result.Summary);
        Assert.Contains("administered", result.Summary);
        string note = Assert.Single(result.Limits, x => x.Contains("administered exclusion"));
        Assert.Contains("50000–50059", note);
        Assert.DoesNotContain("not measured", note);
    }

    [Theory]
    [InlineData("UDP", "127.0.0.1", AddressFamily.InterNetwork)]
    [InlineData("TCP", "::1", AddressFamily.InterNetworkV6)]
    public void AdministeredNoteSaysWhatWasNotMeasured(string protocol, string target, AddressFamily family)
    {
        var result = PortDiagnosis.Analyze([], protocol, target, 50005, false, Administered("50000 50059 *", protocol, family));
        Assert.Equal(Verdict.NoConflictObserved, result.Verdict);
        Assert.Contains(result.Limits, x => x.Contains("administered exclusion") && x.Contains("not measured"));
    }

    [Fact]
    public void AdministeredExclusionDoesNotHideTheOtherChecks()
    {
        var ranges = Administered("2990 3010 *");
        var inUse = PortDiagnosis.Analyze([Wildcard3000], "TCP", "0.0.0.0", 3000, false, ranges);
        Assert.Equal(Verdict.InUse, inUse.Verdict);
        Assert.Null(inUse.Reservation);
        Assert.DoesNotContain(inUse.NextChecks, x => x.Contains("reserved range"));
        Assert.Contains(inUse.Limits, x => x.Contains("administered exclusion"));

        var besideWildcard = PortDiagnosis.Analyze([Wildcard3000], "TCP", "127.0.0.1", 3000, false, ranges);
        Assert.Equal(Verdict.Unknown, besideWildcard.Verdict);
        Assert.Contains(besideWildcard.Limits, x => x.Contains("administered exclusion"));
    }

    [Fact]
    public void ReservedRangeWinsOverAnAdministeredExclusionListedFirst()
    {
        var result = PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 50005, false, Administered("50005 50005 *\n50000 50059"));
        Assert.Equal(Verdict.Reserved, result.Verdict);
        Assert.False(result.Reservation!.Administered);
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

    // Measured 2026-12-24 (PRODUCT.md, "Port error 10013"): a bind beside an HTTP.sys listener on the same address gives 10013.
    [Fact]
    public void SystemPidOnTheSameAddressPredicts10013()
    {
        var row = new Endpoint("TCP", "0.0.0.0:80", "0.0.0.0:0", "LISTENING", 4, 80);
        var result = PortDiagnosis.Analyze([row], "TCP", "0.0.0.0", 80, false, []);
        Assert.Equal(Verdict.InUse, result.Verdict);
        Assert.Contains("10013 (WSAEACCES", result.Summary);
        Assert.DoesNotContain("10048", result.Summary);
    }

    [Fact]
    public void OrdinaryOwnerOnTheSameAddressStillPredicts10048()
    {
        var result = PortDiagnosis.Analyze([Wildcard3000], "TCP", "0.0.0.0", 3000, false, []);
        Assert.Contains("10048 (WSAEADDRINUSE)", result.Summary);
        Assert.DoesNotContain("10013", result.Summary);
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
