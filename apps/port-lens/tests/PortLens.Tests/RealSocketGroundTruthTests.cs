using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using PortLens.Core;
using Xunit;
using Xunit.Abstractions;

namespace PortLens.Tests;

/// <summary>
/// Ground truth on the machine running the tests: open real loopback sockets, capture real netstat/netsh output,
/// diagnose, then perform the real bind or connect and compare with Winsock's actual result. Loopback only; every
/// socket is opened and closed by the test itself.
/// </summary>
public class RealSocketGroundTruthTests(ITestOutputHelper output)
{
    private static string Run(string exe, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args)
        { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
        string text = p.StandardOutput.ReadToEnd();
        Assert.True(p.WaitForExit(30_000), $"{exe} timed out");
        Assert.Equal(0, p.ExitCode);
        return text;
    }

    private static IReadOnlyList<Endpoint> Netstat() => NetstatParser.Parse(Run("netstat.exe", "-ano -p TCP") + Run("netstat.exe", "-ano -p TCPv6"));

    private static IReadOnlyList<ExcludedRange> Reservations() =>
    [
        .. ExcludedPortRangeParser.Parse(Run("netsh.exe", "interface ipv4 show excludedportrange protocol=tcp"), "TCP", AddressFamily.InterNetwork),
        .. ExcludedPortRangeParser.Parse(Run("netsh.exe", "interface ipv6 show excludedportrange protocol=tcp"), "TCP", AddressFamily.InterNetworkV6),
    ];

    /// <summary>Real outcome of binding a fresh exclusive TCP listener socket.</summary>
    private static SocketError TryBind(IPAddress address, int port)
    {
        using var s = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { ExclusiveAddressUse = true };
        try { s.Bind(new IPEndPoint(address, port)); s.Listen(); return SocketError.Success; }
        catch (SocketException ex) { return ex.SocketErrorCode; }
    }

    private static SocketError TryConnect(IPAddress address, int port)
    {
        using var s = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try { s.Connect(new IPEndPoint(address, port)); return SocketError.Success; }
        catch (SocketException ex) { return ex.SocketErrorCode; }
    }

    private static Socket Listen(IPAddress address, int port = 0, bool dualMode = false)
    {
        var s = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        if (dualMode) s.DualMode = true;
        s.Bind(new IPEndPoint(address, port));
        s.Listen();
        return s;
    }

    private Diagnosis Diagnose(string target, int port, bool connect)
    {
        var d = PortDiagnosis.Analyze(Netstat(), "TCP", target, port, connect, Reservations());
        output.WriteLine($"{(connect ? "connect" : "bind")} {target}:{port} -> {d.Verdict}: {d.Summary}");
        return d;
    }

    [Fact]
    public void ListenerOnLoopbackIsInUseAndBindReally10048()
    {
        using var server = Listen(IPAddress.Loopback);
        int port = ((IPEndPoint)server.LocalEndPoint!).Port;
        Assert.Equal(Verdict.InUse, Diagnose("127.0.0.1", port, false).Verdict);
        Assert.Equal(SocketError.AddressAlreadyInUse, TryBind(IPAddress.Loopback, port));
        Assert.Equal(Verdict.ListenerPresent, Diagnose("127.0.0.1", port, true).Verdict);
        Assert.Equal(SocketError.Success, TryConnect(IPAddress.Loopback, port));
    }

    [Fact]
    public void Ipv6OnlyListenerIsAddressMismatchAndIpv4ConnectReallyRefused()
    {
        using var server = Listen(IPAddress.IPv6Loopback);
        int port = ((IPEndPoint)server.LocalEndPoint!).Port;
        if (Netstat().Any(r => r.Port == port && PortDiagnosis.IsTcpListener(r) && r.Local.StartsWith("127.0.0.1:") | r.Local.StartsWith("0.0.0.0:")))
            return; // an unrelated IPv4 listener happens to share the port number; scenario not constructible
        Assert.Equal(Verdict.AddressMismatch, Diagnose("127.0.0.1", port, true).Verdict);
        Assert.Equal(SocketError.ConnectionRefused, TryConnect(IPAddress.Loopback, port));
        Assert.Equal(SocketError.Success, TryConnect(IPAddress.IPv6Loopback, port));
    }

    [Fact]
    public void DualModeListenerIsListedUnderBothFamiliesAndAcceptsIpv4()
    {
        using var server = Listen(IPAddress.IPv6Any, dualMode: true);
        int port = ((IPEndPoint)server.LocalEndPoint!).Port;
        var mine = Netstat().Where(r => r.Port == port && r.ProcessId == Environment.ProcessId && PortDiagnosis.IsTcpListener(r)).Select(r => r.Local).ToArray();
        Assert.Contains($"0.0.0.0:{port}", mine); // premise for treating a [::]-only row as IPv6-only
        Assert.Contains($"[::]:{port}", mine);
        Assert.Equal(Verdict.ListenerPresent, Diagnose("127.0.0.1", port, true).Verdict);
        Assert.Equal(SocketError.Success, TryConnect(IPAddress.Loopback, port));
    }

    [Fact]
    public void Ipv6OnlyWildcardIsAddressMismatchForIpv4()
    {
        using var server = Listen(IPAddress.IPv6Any); // DualMode off: IPV6_V6ONLY
        int port = ((IPEndPoint)server.LocalEndPoint!).Port;
        if (Netstat().Any(r => r.Port == port && r.Local.StartsWith("0.0.0.0:") | r.Local.StartsWith("127.0.0.1:"))) return;
        Assert.Equal(Verdict.AddressMismatch, Diagnose("127.0.0.1", port, true).Verdict);
        Assert.Equal(SocketError.ConnectionRefused, TryConnect(IPAddress.Loopback, port));
        Assert.Equal(Verdict.NoConflictObserved, Diagnose("127.0.0.1", port, false).Verdict);
        Assert.Equal(SocketError.Success, TryBind(IPAddress.Loopback, port));
    }

    [Theory]
    [InlineData(false, SocketError.Success)]
    [InlineData(true, SocketError.AccessDenied)]
    public void SpecificBindBesideWildcardIsUnknownBecauseExclusivityDecides(bool wildcardExclusive, SocketError expected)
    {
        using var server = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { ExclusiveAddressUse = wildcardExclusive };
        server.Bind(new IPEndPoint(IPAddress.Any, 0));
        server.Listen();
        int port = ((IPEndPoint)server.LocalEndPoint!).Port;
        Assert.Equal(Verdict.Unknown, Diagnose("127.0.0.1", port, false).Verdict);
        Assert.Equal(expected, TryBindShared(IPAddress.Loopback, port));
        Assert.Equal(Verdict.InUse, Diagnose("0.0.0.0", port, false).Verdict);
        Assert.Equal(SocketError.AddressAlreadyInUse, TryBindShared(IPAddress.Any, port));
    }

    private static SocketError TryBindShared(IPAddress address, int port)
    {
        using var s = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { ExclusiveAddressUse = false };
        try { s.Bind(new IPEndPoint(address, port)); s.Listen(); return SocketError.Success; }
        catch (SocketException ex) { return ex.SocketErrorCode; }
    }

    [Fact]
    public void ClosedPortIsNoListenerAndConnectReallyRefused()
    {
        int port;
        using (var probe = Listen(IPAddress.Loopback)) port = ((IPEndPoint)probe.LocalEndPoint!).Port;
        var d = Diagnose("127.0.0.1", port, true);
        var real = TryConnect(IPAddress.Loopback, port);
        if (d.Verdict == Verdict.NoListener) Assert.Equal(SocketError.ConnectionRefused, real);
        else Assert.Equal(SocketError.Success, real); // another program grabbed the port meanwhile
    }

    [Fact]
    public void ExcludedRangeIsReservedAndBindReally10013WhenThisMachineHasOne()
    {
        var rows = Netstat();
        var ranges = Reservations().Where(r => r.Family == AddressFamily.InterNetwork && !r.Administered).ToArray();
        output.WriteLine($"IPv4 TCP excluded ranges: {(ranges.Length == 0 ? "none" : string.Join(", ", ranges.Select(r => r.ToString())))}");
        // A range's ports can be in use by the service that reserved them; pick a port no socket currently uses.
        int port = ranges.SelectMany(r => Enumerable.Range(r.Start, r.End - r.Start + 1)).FirstOrDefault(p => !rows.Any(r => r.Port == p));
        if (port == 0) { output.WriteLine("No free port inside an IPv4 TCP excluded range on this machine; scenario skipped."); return; }
        Assert.Equal(Verdict.Reserved, Diagnose("127.0.0.1", port, false).Verdict);
        Assert.Equal(SocketError.AccessDenied, TryBind(IPAddress.Loopback, port));
    }

    [Fact]
    public void AdministeredExclusionIsNotReservedAndBindReallySucceedsWhenThisMachineHasOne()
    {
        var rows = Netstat();
        var all = Reservations().Where(r => r.Family == AddressFamily.InterNetwork).ToArray();
        int port = all.Where(r => r.Administered).SelectMany(r => Enumerable.Range(r.Start, r.End - r.Start + 1))
            .FirstOrDefault(p => !rows.Any(r => r.Port == p) && !all.Any(r => !r.Administered && r.Contains(p)));
        if (port == 0) { output.WriteLine("No free port inside an administered IPv4 TCP exclusion on this machine; scenario skipped."); return; }
        Assert.Equal(Verdict.NoConflictObserved, Diagnose("127.0.0.1", port, false).Verdict);
        Assert.Equal(SocketError.Success, TryBind(IPAddress.Loopback, port));
    }

    [Fact]
    public void HttpSysListenerIsInUseAndBindReally10013WhenAllowedToListen()
    {
        int port;
        using (var probe = Listen(IPAddress.Loopback)) port = ((IPEndPoint)probe.LocalEndPoint!).Port;
        using var http = new HttpListener();
        http.Prefixes.Add($"http://+:{port}/");
        try { http.Start(); }
        catch (HttpListenerException ex) when (ex.ErrorCode == 5)
        { output.WriteLine("Listening through HTTP.sys on all addresses needs an administrator here; scenario skipped."); return; }
        var d = Diagnose("0.0.0.0", port, false);
        Assert.Equal(Verdict.InUse, d.Verdict);
        Assert.Contains(d.Evidence, r => r.ProcessId == PortDiagnosis.SystemPid);
        Assert.Equal(SocketError.AccessDenied, TryBindShared(IPAddress.Any, port));
        Assert.Contains("10013", d.Summary);
        Assert.DoesNotContain("10048", d.Summary);
    }
}
