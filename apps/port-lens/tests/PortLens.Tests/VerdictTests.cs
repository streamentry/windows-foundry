using System.Net.Sockets;
using PortLens.Core;
using Xunit;

namespace PortLens.Tests;

/// <summary>
/// Each case is a netstat snapshot and outcome measured on Windows 11 26200 with real sockets
/// (holder process + real bind/connect attempt; see PRODUCT.md, 2026-12-15).
/// </summary>
public class VerdictTests
{
    private static Endpoint Tcp(string local, int pid = 42) => new("TCP", local, local.StartsWith('[') ? "[::]:0" : "0.0.0.0:0", "LISTENING", pid, int.Parse(local[(local.LastIndexOf(':') + 1)..]));
    private static Endpoint Udp(string local, int pid = 42) => new("UDP", local, "*:*", "", pid, int.Parse(local[(local.LastIndexOf(':') + 1)..]));
    private static readonly IReadOnlyList<ExcludedRange> None = [];
    private static Verdict V(Endpoint[] rows, string proto, string target, bool connect) =>
        PortDiagnosis.Analyze(rows, proto, target, 3000, connect, None, new Dictionary<int, string> { [42] = "node" }).Verdict;

    [Theory]
    // measured: bind same specific address -> AddressAlreadyInUse
    [InlineData("127.0.0.1", "127.0.0.1", Verdict.InUse)]
    [InlineData("[::1]", "::1", Verdict.InUse)]
    [InlineData("0.0.0.0", "0.0.0.0", Verdict.InUse)]
    // measured: other family is unaffected -> ok
    [InlineData("127.0.0.1", "::1", Verdict.NothingObserved)]
    [InlineData("[::1]", "127.0.0.1", Verdict.NothingObserved)]
    // measured: wildcard vs specific succeeds unless either side asks for exclusive use (then 10013 or 10048)
    [InlineData("0.0.0.0", "127.0.0.1", Verdict.DependsOnSocketOptions)]
    [InlineData("127.0.0.1", "0.0.0.0", Verdict.DependsOnSocketOptions)]
    public void TcpBind(string held, string target, Verdict expected) =>
        Assert.Equal(expected, V([Tcp(held + ":3000")], "TCP", target, false));

    [Theory]
    // measured: connect succeeds to same-family specific or wildcard listener
    [InlineData("127.0.0.1", "127.0.0.1", Verdict.ListenerFound)]
    [InlineData("0.0.0.0", "127.0.0.1", Verdict.ListenerFound)]
    [InlineData("[::]", "::1", Verdict.ListenerFound)]
    // measured: ConnectionRefused across families (a server on ::1 only, reached via 127.0.0.1)
    [InlineData("[::1]", "127.0.0.1", Verdict.AddressFamilyMismatch)]
    [InlineData("[::]", "127.0.0.1", Verdict.AddressFamilyMismatch)]
    [InlineData("127.0.0.1", "::1", Verdict.AddressFamilyMismatch)]
    public void TcpConnect(string held, string target, Verdict expected) =>
        Assert.Equal(expected, V([Tcp(held + ":3000")], "TCP", target, true));

    [Fact]
    public void DualStackListenerAcceptsBothFamilies()
    {
        // measured: a DualMode [::] socket appears as both rows and accepts 127.0.0.1 and ::1
        Endpoint[] rows = [Tcp("0.0.0.0:3000"), Tcp("[::]:3000")];
        Assert.Equal(Verdict.ListenerFound, V(rows, "TCP", "127.0.0.1", true));
        Assert.Equal(Verdict.ListenerFound, V(rows, "TCP", "::1", true));
        // measured: further binds still succeed, so this is not reported as "in use"
        Assert.Equal(Verdict.DependsOnSocketOptions, V(rows, "TCP", "0.0.0.0", false));
    }

    [Fact]
    public void NothingListeningIsRefused()
    {
        var d = PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 3000, true, None, null);
        Assert.Equal(Verdict.NothingListening, d.Verdict);
        Assert.Contains("10061", d.Summary);
    }

    [Fact]
    public void UdpUsesBoundSocketsWithoutState()
    {
        Assert.Equal(Verdict.InUse, V([Udp("127.0.0.1:3000")], "UDP", "127.0.0.1", false));
        Assert.Equal(Verdict.NothingObserved, V([Udp("127.0.0.1:3000")], "TCP", "127.0.0.1", false));
    }

    [Fact]
    public void NamesTheProcessThatHoldsThePort()
    {
        var d = PortDiagnosis.Analyze([Tcp("127.0.0.1:3000")], "TCP", "127.0.0.1", 3000, false, None, new Dictionary<int, string> { [42] = "node" });
        Assert.Contains("PID 42 (node)", d.Summary);
        Assert.Contains("10048", d.Summary);
    }

    [Fact]
    public void ExcludedRangeExplainsAccessDeniedThatNetstatCannotShow()
    {
        var ranges = ExcludedRangeParser.Parse(NetshSample, "TCP", AddressFamily.InterNetwork);
        var d = PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 50020, false, ranges, null);
        Assert.Equal(Verdict.Reserved, d.Verdict);
        Assert.Contains("50000–50059", d.Summary);
        Assert.Contains("10013", d.Summary);
        // the IPv4 reservation does not apply to an IPv6 bind
        Assert.Equal(Verdict.NothingObserved, PortDiagnosis.Analyze([], "TCP", "::1", 50020, false, ranges, null).Verdict);
    }

    [Fact]
    public void UnreadExclusionsAreStatedAsALimit()
    {
        var d = PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 3000, false, excluded: null, names: null);
        Assert.Contains(d.Limits, l => l.Contains("could not be read"));
        Assert.DoesNotContain(PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 3000, false, None, null).Limits, l => l.Contains("could not be read"));
    }

    [Fact]
    public void ErrorMessageHasNoMojibake()
    {
        var ex = Assert.Throws<ArgumentException>(() => PortDiagnosis.Analyze([], "TCP", "127.0.0.1", 0, false));
        Assert.Contains("1–65535", ex.Message);
    }

    private const string NetshSample = """

        Protocol tcp Port Exclusion Ranges

        Start Port    End Port
        ----------    --------
              1080        1179
             50000       50059     *
             51234       not-a-port

        * - Administered port exclusions.

        """;

    [Fact]
    public void ParsesNetshRangesAndAdministeredMarker()
    {
        var ranges = ExcludedRangeParser.Parse(NetshSample, "TCP", AddressFamily.InterNetwork);
        Assert.Equal([(1080, 1179, false), (50000, 50059, true)], ranges.Select(r => (r.Start, r.End, r.Administered)));
    }
}
