using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace PortLens.Core;

/// <summary>What the snapshot says will happen. Each verdict states its cause; the uncertain ones say why.</summary>
public enum Verdict
{
    /// <summary>Bind: nothing in the snapshot overlaps; expected to succeed (not proven).</summary>
    NothingObserved,
    /// <summary>Bind: the same address and port are already bound by another program (10048).</summary>
    InUse,
    /// <summary>Bind: the port is inside a range Windows has excluded (10013 access denied).</summary>
    Reserved,
    /// <summary>Bind: a wildcard and a specific address overlap; the result depends on exclusive-use options.</summary>
    DependsOnSocketOptions,
    /// <summary>Connect: a listener accepting this address was observed.</summary>
    ListenerFound,
    /// <summary>Connect: listeners exist only on the other address family (IPv4 vs IPv6); refused (10061).</summary>
    AddressFamilyMismatch,
    /// <summary>Connect: nothing listens on this port; refused (10061).</summary>
    NothingListening,
}

public sealed record Diagnosis(string Summary, IReadOnlyList<Endpoint> Evidence, IReadOnlyList<string> Limits)
{
    public Verdict Verdict { get; init; }
}

/// <summary>A port range Windows will not let ordinary programs bind, from <c>netsh interface ipvX show excludedportrange</c>.</summary>
public sealed record ExcludedRange(string Protocol, AddressFamily Family, int Start, int End, bool Administered);

public static class ExcludedRangeParser
{
    /// <summary>
    /// Parses <c>netsh interface ipv4|ipv6 show excludedportrange protocol=tcp|udp</c> output: rows of
    /// "start end" with an optional trailing "*" for administered exclusions. Other lines are ignored.
    /// </summary>
    public static IReadOnlyList<ExcludedRange> Parse(string output, string protocol, AddressFamily family)
    {
        var ranges = new List<ExcludedRange>();
        using var reader = new StringReader(output);
        while (reader.ReadLine() is { } line)
        {
            var t = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length is < 2 or > 3 || t.Length == 3 && t[2] != "*") continue;
            if (!int.TryParse(t[0], NumberStyles.None, CultureInfo.InvariantCulture, out int start) ||
                !int.TryParse(t[1], NumberStyles.None, CultureInfo.InvariantCulture, out int end) ||
                start is < 1 or > 65535 || end < start || end > 65535) continue;
            ranges.Add(new(protocol, family, start, end, t.Length == 3));
        }
        return ranges.AsReadOnly();
    }
}

/// <summary>
/// Explains a local bind or connect failure from a read-only snapshot. The rules were measured on Windows 11
/// with real sockets (see PRODUCT.md): a default socket may bind a specific address while another program holds
/// the wildcard (and the reverse) unless either asks for exclusive use; a dual-stack [::] listener shows as both
/// 0.0.0.0 and [::] rows of one process; IPv4 and IPv6 loopback listeners do not accept each other's connections.
/// </summary>
public static class PortDiagnosis
{
    private static IPAddress? Address(string endpoint)
    {
        int colon = endpoint.LastIndexOf(':');
        if (colon < 1) return null;
        string value = endpoint[..colon].Trim('[', ']');
        return IPAddress.TryParse(value, out var address) ? address : null;
    }

    private static bool Wildcard(IPAddress a) => a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any);
    private static string Family(AddressFamily f) => f == AddressFamily.InterNetworkV6 ? "IPv6" : "IPv4";

    public static Diagnosis Analyze(IEnumerable<Endpoint> rows, string protocol, string target, int port, bool connect) =>
        Analyze(rows, protocol, target, port, connect, excluded: null, names: null);

    /// <param name="excluded">Excluded ranges from netsh, or null when they could not be read.</param>
    /// <param name="names">Process names by PID, when known.</param>
    public static Diagnosis Analyze(IEnumerable<Endpoint> rows, string protocol, string target, int port, bool connect,
        IReadOnlyList<ExcludedRange>? excluded, IReadOnlyDictionary<int, string>? names)
    {
        if (protocol is not ("TCP" or "UDP") || port is < 1 or > 65535 || !IPAddress.TryParse(target, out var wanted))
            throw new ArgumentException("Choose TCP or UDP, a numeric IP address and port 1–65535.");
        if (!IPAddress.IsLoopback(wanted) && !Wildcard(wanted))
            throw new ArgumentException("This diagnostic supports loopback and wildcard addresses only.");
        if (connect && (Wildcard(wanted) || protocol == "UDP"))
            throw new ArgumentException("Connect diagnosis supports TCP to a specific loopback address.");

        string Who(Endpoint r) => names is not null && names.TryGetValue(r.ProcessId, out var n) && n.Length > 0 ? $"PID {r.ProcessId} ({n})" : $"PID {r.ProcessId}";
        var candidates = rows.Where(r => r.Protocol == protocol && r.Port == port && Address(r.Local) is not null).ToArray();
        bool Bound(Endpoint r) => protocol == "UDP" || r.State.Equals("LISTENING", StringComparison.OrdinalIgnoreCase);
        var bound = candidates.Where(Bound).ToArray();
        var sameFamily = bound.Where(r => Address(r.Local)!.AddressFamily == wanted.AddressFamily).ToArray();
        var otherFamily = bound.Where(r => Address(r.Local)!.AddressFamily != wanted.AddressFamily).ToArray();

        var limits = new List<string>
        {
            "Snapshot only; no connection, bind attempt or process termination was performed, and things may have changed since.",
            "Firewall rules, WSL/container port forwarding and the server's own errors are not checked.",
        };
        if (excluded is null) limits.Add("Excluded port ranges could not be read, so a reservation (access denied 10013) is not ruled out.");
        if (candidates.Any(r => !Bound(r))) limits.Add("Connections in other TCP states use this port; only LISTENING rows are treated as listeners.");

        Diagnosis Result(Verdict verdict, string summary) => new(summary, candidates, limits.AsReadOnly()) { Verdict = verdict };

        if (connect)
        {
            var accepting = sameFamily.FirstOrDefault(r => Address(r.Local)!.Equals(wanted) || Wildcard(Address(r.Local)!));
            if (accepting is not null)
                return Result(Verdict.ListenerFound, $"A matching TCP listener was observed: {Who(accepting)} listens on {accepting.Local}, which accepts {target}. Connectivity is not proven (firewall or server errors).");
            if (otherFamily.Length > 0)
            {
                var other = otherFamily[0];
                string loop = wanted.AddressFamily == AddressFamily.InterNetwork ? "::1" : "127.0.0.1";
                return Result(Verdict.AddressFamilyMismatch,
                    $"The connection will be refused: the only listener on port {port} is {Who(other)} on {other.Local} ({Family(Address(other.Local)!.AddressFamily)}), and {target} is {Family(wanted.AddressFamily)}. " +
                    $"Connect to {loop} instead, or make the server listen on both families. \"localhost\" may resolve to either.");
            }
            return Result(Verdict.NothingListening, $"Nothing is listening on port {port}, so the connection is refused (10061). Start the server, or check the port it actually uses.");
        }

        var range = excluded?.FirstOrDefault(r => r.Protocol == protocol && r.Family == wanted.AddressFamily && port >= r.Start && port <= r.End);
        if (range is not null)
            return Result(Verdict.Reserved,
                $"Port {port} is inside a range Windows has excluded ({range.Start}–{range.End}, {(range.Administered ? "set by an administrator" : "often reserved by Hyper-V, WSL or Docker")}). " +
                "Binding fails with access denied (10013) even though nothing is listening. Choose a port outside the range.");

        // A dual-stack listener appears as 0.0.0.0 and [::] rows of the same process. Measured: other binds on the
        // same port still succeed, but which program receives a connection is then unclear.
        var dual = bound.Where(r => Wildcard(Address(r.Local)!)).GroupBy(r => r.ProcessId).FirstOrDefault(g => g.Select(r => Address(r.Local)!.AddressFamily).Distinct().Count() == 2);
        if (dual is not null)
            return Result(Verdict.DependsOnSocketOptions,
                $"{Who(dual.First())} holds port {port} with a dual-stack listener (0.0.0.0 and [::]). A second bind usually succeeds unless a program asks for exclusive use, but connections may then reach either program.");

        var exact = sameFamily.FirstOrDefault(r => Address(r.Local)!.Equals(wanted));
        if (exact is not null)
            return Result(Verdict.InUse, $"{target}:{port} is already bound by {Who(exact)}. Binding the same address fails with \"address already in use\" (10048). Stop that program or choose another port.");

        var overlap = sameFamily.FirstOrDefault(r => Wildcard(wanted) || Wildcard(Address(r.Local)!));
        if (overlap is not null)
            return Result(Verdict.DependsOnSocketOptions,
                $"{Who(overlap)} holds {overlap.Local}, which overlaps {target}:{port}. A matching endpoint was observed; binding succeeds only if neither program asks for exclusive use. " +
                "If that program did, you get access denied (10013); if yours does, \"address already in use\" (10048).");

        if (otherFamily.Length > 0) limits.Add("Other address-family rows exist; dual-stack behavior or IPv4/IPv6 mismatch is possible, not proven.");
        return Result(Verdict.NothingObserved,
            $"No program in the snapshot uses {target}:{port}{(excluded is null ? "" : " and no excluded range covers it")}. Binding should succeed, but this does not prove the port is available.");
    }
}
