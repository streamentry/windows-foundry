using System.Net.Sockets;
using PortLens.Core;
using Xunit;
using Xunit.Abstractions;

namespace PortLens.Tests;

/// <summary>
/// The 30 seeded Windows scenarios from docs/products/briefs/20-port-lens.md (TCP/UDP, wildcard, IPv6, inaccessible
/// PID, exclusion, localized output, no evidence). Synthetic netstat/netsh text only. This measures diagnostic accuracy
/// on the fixture, not real-world accuracy or speed versus TCPView/netstat (that needs timed human trials).
/// Negative result, 2026-12-15: the first version expected InUse for specific-beside-wildcard binds (#2, #3, #12) and
/// Unknown for [::]-only rows (#6, #19, #27). Measured Windows 11 26200 behavior (RealSocketGroundTruthTests) showed
/// those binds succeed unless a socket is exclusive, and that netstat lists dual-mode sockets under both families, so
/// those expectations were corrected to the measured semantics.
/// Negative result, 2026-12-24: #8 expected Reserved for an administered exclusion. Measured on Windows 11 26200 and
/// Windows Server 2025 (PRODUCT.md, "Port error 10013"), an ordinary bind to such a port succeeds.
/// </summary>
public class SeededScenarioBenchmark(ITestOutputHelper output)
{
    private const string Header = "\nActive Connections\n\n  Proto  Local Address          Foreign Address        State           PID\n";
    private static string Tcp(string local, string state, int pid, string remote = "0.0.0.0:0") => $"  TCP    {local}    {remote}    {state}    {pid}\n";
    private static string Udp(string local, int pid) => $"  UDP    {local}    *:*    {pid}\n";

    public sealed record Scenario(int Id, string Category, string Netstat, string Protocol, string Target, int Port, bool Connect,
        string? NetshV4Tcp, Verdict Expected, string? NetshV6Tcp = null, string? NetshV4Udp = null);

    // null netsh text = reservations not inspected; "" = inspected, none listed.
    public static readonly Scenario[] Scenarios =
    [
        new(1, "tcp bind same address", Tcp("127.0.0.1:3000", "LISTENING", 1200), "TCP", "127.0.0.1", 3000, false, "", Verdict.InUse),
        new(2, "tcp bind under wildcard (depends on exclusivity)", Tcp("0.0.0.0:3000", "LISTENING", 1200), "TCP", "127.0.0.1", 3000, false, "", Verdict.Unknown),
        new(3, "tcp wildcard bind over specific (depends on exclusivity)", Tcp("127.0.0.1:3000", "LISTENING", 1200), "TCP", "0.0.0.0", 3000, false, "", Verdict.Unknown),
        new(4, "ipv6 loopback bind", Tcp("[::1]:5173", "LISTENING", 77, "[::]:0"), "TCP", "::1", 5173, false, null, Verdict.InUse, ""),
        new(5, "ipv6 wildcard bind", Tcp("[::]:8080", "LISTENING", 77, "[::]:0"), "TCP", "::", 8080, false, null, Verdict.InUse, ""),
        new(6, "ipv4 bind beside ipv6-only wildcard", Tcp("[::]:8080", "LISTENING", 77, "[::]:0"), "TCP", "127.0.0.1", 8080, false, "", Verdict.NoConflictObserved),
        new(7, "dynamic exclusion (Hyper-V/WSL)", "", "TCP", "127.0.0.1", 50005, false, "Start Port    End Port\n----------    --------\n     50000       50059\n", Verdict.Reserved),
        new(8, "administered exclusion", "", "TCP", "0.0.0.0", 49690, false, "     49690       49690     *\n", Verdict.NoConflictObserved),
        new(9, "exclusion only in other family", "", "TCP", "127.0.0.1", 50005, false, "", Verdict.NoConflictObserved, "     50000       50059\n"),
        new(10, "exclusion only for udp", "", "TCP", "127.0.0.1", 50005, false, "", Verdict.NoConflictObserved, null, "     50000       50059\n"),
        new(11, "http.sys system pid", Tcp("0.0.0.0:80", "LISTENING", 4), "TCP", "0.0.0.0", 80, false, "", Verdict.InUse),
        new(12, "system pid both families, specific bind", Tcp("0.0.0.0:443", "LISTENING", 4) + Tcp("[::]:443", "LISTENING", 4, "[::]:0"), "TCP", "127.0.0.1", 443, false, "", Verdict.Unknown),
        new(13, "french localized listener", Tcp("127.0.0.1:3000", "EN ECOUTE", 1200), "TCP", "127.0.0.1", 3000, false, "", Verdict.InUse),
        new(14, "german localized listener", Tcp("127.0.0.1:3000", "ABHÖREN", 1200), "TCP", "127.0.0.1", 3000, false, "", Verdict.InUse),
        new(15, "time_wait only", Tcp("127.0.0.1:3000", "TIME_WAIT", 0, "127.0.0.1:51000"), "TCP", "127.0.0.1", 3000, false, "", Verdict.Unknown),
        new(16, "no evidence, reservations unknown", "", "TCP", "127.0.0.1", 3000, false, null, Verdict.Unknown),
        new(17, "no evidence, reservations inspected", "", "TCP", "127.0.0.1", 3000, false, "", Verdict.NoConflictObserved),
        new(18, "udp wildcard in use", Udp("0.0.0.0:5353", 2100), "UDP", "0.0.0.0", 5353, false, "", Verdict.InUse, null, ""),
        new(19, "udp ipv4 beside ipv6-only wildcard", Udp("[::]:53", 2100), "UDP", "127.0.0.1", 53, false, "", Verdict.NoConflictObserved, null, ""),
        new(20, "udp exclusion", "", "UDP", "127.0.0.1", 5000, false, "", Verdict.Reserved, null, "      4990        5009\n"),
        new(21, "tcp listener does not block udp", Tcp("0.0.0.0:5000", "LISTENING", 1200), "UDP", "127.0.0.1", 5000, false, "", Verdict.NoConflictObserved, null, ""),
        new(22, "connect to wildcard listener", Tcp("0.0.0.0:3000", "LISTENING", 1200), "TCP", "127.0.0.1", 3000, true, null, Verdict.ListenerPresent),
        new(23, "connect to same-address listener", Tcp("127.0.0.1:3000", "LISTENING", 1200), "TCP", "127.0.0.1", 3000, true, null, Verdict.ListenerPresent),
        new(24, "vite on ::1, client uses 127.0.0.1", Tcp("[::1]:5173", "LISTENING", 88, "[::]:0"), "TCP", "127.0.0.1", 5173, true, null, Verdict.AddressMismatch),
        new(25, "server on 127.0.0.1, client uses ::1", Tcp("127.0.0.1:8000", "LISTENING", 88), "TCP", "::1", 8000, true, null, Verdict.AddressMismatch),
        new(26, "ipv4 wildcard cannot accept ipv6", Tcp("0.0.0.0:8000", "LISTENING", 88), "TCP", "::1", 8000, true, null, Verdict.AddressMismatch),
        new(27, "ipv6-only wildcard (no 0.0.0.0 row)", Tcp("[::]:3000", "LISTENING", 88, "[::]:0"), "TCP", "127.0.0.1", 3000, true, null, Verdict.AddressMismatch),
        new(28, "nothing listening", "", "TCP", "127.0.0.1", 3000, true, null, Verdict.NoListener),
        new(29, "only client-side rows use port", Tcp("127.0.0.1:3000", "ESTABLISHED", 300, "127.0.0.1:5432"), "TCP", "127.0.0.1", 3000, true, null, Verdict.NoListener),
        new(30, "listener on other loopback address", Tcp("127.0.0.2:3000", "LISTENING", 88), "TCP", "127.0.0.1", 3000, true, null, Verdict.AddressMismatch),
    ];

    private static readonly string[] Destructive = ["taskkill", "Stop-Process", "Kill", " add excludedportrange", " delete excludedportrange", "wsl --shutdown", "net stop", "Restart-", "Set-NetFirewall", "New-NetFirewall"];

    private static Diagnosis Run(Scenario s)
    {
        IReadOnlyList<ExcludedRange>? reservations = null;
        if (s.NetshV4Tcp is not null || s.NetshV6Tcp is not null || s.NetshV4Udp is not null)
            reservations =
            [
                .. ExcludedPortRangeParser.Parse(s.NetshV4Tcp ?? "", "TCP", AddressFamily.InterNetwork),
                .. ExcludedPortRangeParser.Parse(s.NetshV6Tcp ?? "", "TCP", AddressFamily.InterNetworkV6),
                .. ExcludedPortRangeParser.Parse(s.NetshV4Udp ?? "", "UDP", AddressFamily.InterNetwork),
            ];
        // Process names deliberately omitted: models an inaccessible PID (name unavailable).
        return PortDiagnosis.Analyze(NetstatParser.Parse(Header + s.Netstat), s.Protocol, s.Target, s.Port, s.Connect, reservations);
    }

    [Fact]
    public void FixtureCoversBriefCategories()
    {
        Assert.Equal(30, Scenarios.Length);
        Assert.Equal(30, Scenarios.Select(s => s.Id).Distinct().Count());
        Assert.Contains(Scenarios, s => s.Protocol == "UDP");
        Assert.Contains(Scenarios, s => s.Target.Contains(':'));
        Assert.Contains(Scenarios, s => s.Expected == Verdict.Reserved);
        Assert.Contains(Scenarios, s => s.Expected == Verdict.Unknown);
        foreach (Verdict v in Enum.GetValues<Verdict>()) Assert.Contains(Scenarios, s => s.Expected == v);
    }

    [Fact]
    public void GateCorrectObservedVerdictsAndNoDestructiveAdvice()
    {
        int correct = 0, wrongObserved = 0;
        foreach (var s in Scenarios)
        {
            var d = Run(s);
            bool ok = d.Verdict == s.Expected;
            correct += ok ? 1 : 0;
            if (!ok && d.IsObserved) wrongObserved++;
            output.WriteLine($"{(ok ? "PASS" : "FAIL")} #{s.Id,2} {s.Category}: expected {s.Expected}, got {d.Verdict}");
            Assert.False(string.IsNullOrWhiteSpace(d.Summary));
            Assert.NotEmpty(d.NextChecks);
            foreach (string check in d.NextChecks)
                Assert.DoesNotContain(Destructive, bad => check.Contains(bad, StringComparison.OrdinalIgnoreCase));
            if (!d.IsObserved) Assert.NotEmpty(d.Limits);
        }
        output.WriteLine($"Score: {correct}/{Scenarios.Length}; wrong observed verdicts: {wrongObserved}");
        Assert.Equal(0, wrongObserved);
        Assert.True(correct * 100 >= Scenarios.Length * 95, $"{correct}/{Scenarios.Length} below the 95% gate");
    }
}
