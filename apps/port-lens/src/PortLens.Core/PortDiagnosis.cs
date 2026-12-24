using System.Net;
using System.Net.Sockets;

namespace PortLens.Core;

/// <summary>What the snapshot shows. Observed verdicts cite evidence rows or ranges; hedged verdicts say what is unknown.</summary>
public enum Verdict
{
    /// <summary>Bind: an overlapping socket already owns the address and port.</summary>
    InUse,
    /// <summary>Bind: a program reserved the port (excluded port range without an asterisk in netsh), a common cause of error 10013 (WSAEACCES).</summary>
    Reserved,
    /// <summary>Connect: a listener exists on the port, but only on another address or address family.</summary>
    AddressMismatch,
    /// <summary>Connect: a matching listener was observed. Reachability is still not proven.</summary>
    ListenerPresent,
    /// <summary>Connect: nothing listens on the port in any family; a refusal (10061) is expected.</summary>
    NoListener,
    /// <summary>Bind: no overlapping socket or reservation was observed, and reservations were inspected.</summary>
    NoConflictObserved,
    /// <summary>The snapshot cannot decide; <see cref="Diagnosis.Summary"/> gives the reason.</summary>
    Unknown,
}

public sealed record Diagnosis(
    Verdict Verdict,
    string Summary,
    IReadOnlyList<Endpoint> Evidence,
    ExcludedRange? Reservation,
    IReadOnlyList<string> NextChecks,
    IReadOnlyList<string> Limits)
{
    public bool IsObserved => Verdict is not (Verdict.Unknown or Verdict.NoConflictObserved);
}

public static class PortDiagnosis
{
    public const int SystemPid = 4;

    internal static IPAddress? Address(string endpoint)
    {
        int colon = endpoint.LastIndexOf(':');
        if (colon < 1) return null;
        string value = endpoint[..colon].Trim('[', ']');
        int zone = value.IndexOf('%');
        if (zone > 0) value = value[..zone];
        return IPAddress.TryParse(value, out var address) ? address : null;
    }

    private static bool IsWildcard(IPAddress address) => address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any);

    /// <summary>
    /// TCP listener test that does not depend on localized state text: netstat prints a listener's foreign address
    /// with port 0 (0.0.0.0:0 or [::]:0) in every display language.
    /// </summary>
    public static bool IsTcpListener(Endpoint row) =>
        row.Protocol == "TCP" && (row.State.Equals("LISTENING", StringComparison.OrdinalIgnoreCase) || row.Remote.EndsWith(":0", StringComparison.Ordinal));

    public static Diagnosis Analyze(
        IEnumerable<Endpoint> rows, string protocol, string target, int port, bool connect,
        IReadOnlyList<ExcludedRange>? reservations = null, IReadOnlyDictionary<int, string>? processNames = null)
    {
        if (protocol is not ("TCP" or "UDP") || port is < 1 or > 65535 || !IPAddress.TryParse(target, out var wanted))
            throw new ArgumentException("Choose TCP or UDP, a numeric IP address and port 1–65535.");
        if (!IPAddress.IsLoopback(wanted) && !IsWildcard(wanted))
            throw new ArgumentException("This diagnostic supports loopback and wildcard addresses only.");
        if (connect && (IsWildcard(wanted) || protocol == "UDP"))
            throw new ArgumentException("Connect diagnosis supports TCP to a specific loopback address.");

        var onPort = rows.Where(r => r.Protocol == protocol && r.Port == port)
            .Select(r => (Row: r, Address: Address(r.Local))).Where(x => x.Address is not null).ToArray();
        string Owner(int pid)
        {
            string name = processNames is not null && processNames.TryGetValue(pid, out var n) ? n : "name unavailable";
            return pid == SystemPid ? $"PID {pid} (System; often HTTP.sys)" : $"PID {pid} ({name})";
        }
        string Owners(IEnumerable<Endpoint> e) => string.Join(", ", e.Select(r => r.ProcessId).Distinct().Order().Select(Owner));

        var limits = new List<string>
        {
            "Snapshot only: no bind, connection, probe or process termination was performed, and sockets may have changed since.",
            "Firewall rules, socket options (SO_REUSEADDR, SO_EXCLUSIVEADDRUSE) and WSL/container port forwarding are not inspected.",
        };
        if (reservations is null)
            limits.Add("Excluded port ranges were not inspected.");
        var next = new List<string>();
        ExcludedRange? reservation = null;

        if (connect)
        {
            var listeners = onPort.Where(x => IsTcpListener(x.Row)).ToArray();
            var accepting = listeners.Where(x => x.Address!.AddressFamily == wanted.AddressFamily &&
                                                 (IsWildcard(x.Address) || x.Address.Equals(wanted))).ToArray();
            if (accepting.Length > 0)
            {
                next.Add($"If the client still fails, check that the client uses {Format(wanted, port)} and that no firewall or proxy intercepts loopback.");
                return Result(Verdict.ListenerPresent,
                    $"A TCP listener accepting {Format(wanted, port)} was observed: {Owners(accepting.Select(x => x.Row))}. Connectivity is not proven.",
                    accepting, null);
            }
            // Windows netstat lists a dual-mode [::] socket under both families (verified by RealSocketGroundTruthTests), so a
            // listener seen only in the other family really does not accept this family.
            if (listeners.Length > 0)
            {
                string where = string.Join(", ", listeners.Select(x => x.Row.Local).Distinct());
                next.Add($"Connect to {where} instead, or configure the server to listen on {Format(wanted, port)} (or a wildcard address of that family).");
                if (IPAddress.IsLoopback(wanted))
                    next.Add("'localhost' can resolve to ::1 or 127.0.0.1 depending on the client; use an explicit address on both sides.");
                return Result(Verdict.AddressMismatch,
                    $"Port {port} has a listener, but only on {where}: {Owners(listeners.Select(x => x.Row))}. A socket bound there does not accept {Format(wanted, port)}.",
                    listeners, null);
            }
            next.Add("Start the server and confirm the port it reports; if it runs in WSL 2 or a container, check that the port is forwarded to Windows.");
            string other = onPort.Length > 0 ? $" {onPort.Length} non-listening row(s) use the port as a local port." : "";
            return Result(Verdict.NoListener,
                $"No TCP listener on port {port} in any address family. A connection to {Format(wanted, port)} is expected to be refused (10061).{other}",
                onPort, null);
        }

        // Bind rules measured on Windows 11 (see RealSocketGroundTruthTests): an exact same-family address match always fails
        // with 10048; a specific address beside a wildcard (either order) succeeds unless an exclusive socket is involved.
        // Exception measured 2026-12-24 (PRODUCT.md, "Port error 10013"): the same address as an HTTP.sys listener (PID 4) fails with 10013.
        bool Bound(Endpoint r) => protocol == "UDP" || IsTcpListener(r);
        bool Exact(IPAddress a) => a.AddressFamily == wanted.AddressFamily && (a.Equals(wanted) || IsWildcard(a) && IsWildcard(wanted));
        bool Partial(IPAddress a) => a.AddressFamily == wanted.AddressFamily && !Exact(a) && (IsWildcard(a) || IsWildcard(wanted));
        var blocking = onPort.Where(x => Exact(x.Address!) && Bound(x.Row)).ToArray();
        var partial = onPort.Where(x => Partial(x.Address!) && Bound(x.Row)).ToArray();
        var lingering = onPort.Where(x => Exact(x.Address!) && !Bound(x.Row)).ToArray();
        // Measured 2026-12-24 (PRODUCT.md, "Port error 10013"): only a range reserved by a program refuses the bind. An ordinary
        // bind inside an administered exclusion (asterisk in netsh) succeeds, so that is a note and never the verdict.
        var exclusions = (reservations ?? []).Where(r => r.Protocol == protocol && r.Family == wanted.AddressFamily && r.Contains(port)).ToArray();
        reservation = exclusions.FirstOrDefault(r => !r.Administered);
        var administered = exclusions.FirstOrDefault(r => r.Administered);
        if (administered is not null)
        {
            bool measured = protocol == "TCP" && wanted.AddressFamily == AddressFamily.InterNetwork;
            limits.Add($"The port is inside an administered exclusion ({administered.Start}–{administered.End}, marked with an asterisk in netsh). " +
                       "It keeps Windows from handing the port out automatically; a program that asks for the port by number can still open it" +
                       (measured ? "." : " (measured for TCP over IPv4, not measured for this protocol and address family)."));
        }
        // Measured (tests/PortLens.Tests/Fixtures/measured-*.tsv): one dual-mode [::] TCP listener is listed as both
        // 0.0.0.0:P and [::]:P by one PID, and a new wildcard bind of either family still succeeds beside it. Two separate
        // wildcard listeners in one process produce the same two rows and do block, so the snapshot cannot decide.
        // PID 4 (HTTP.sys) is not covered by that measurement and keeps the InUse verdict.
        bool PairedWildcard(Endpoint r, IPAddress a) =>
            protocol == "TCP" && IsWildcard(a) && r.ProcessId != SystemPid &&
            onPort.Any(o => IsTcpListener(o.Row) && o.Row.ProcessId == r.ProcessId && o.Address!.AddressFamily != a.AddressFamily && IsWildcard(o.Address));
        var dualModeCandidates = blocking.Length > 0 && blocking.All(x => PairedWildcard(x.Row, x.Address!)) ? blocking : Array.Empty<(Endpoint Row, IPAddress? Address)>();
        if (dualModeCandidates.Length > 0) blocking = [];

        if (blocking.Length > 0)
        {
            var pids = blocking.Select(x => x.Row.ProcessId).Distinct().ToArray();
            foreach (int pid in pids.Order())
                next.Add(pid == SystemPid
                    ? "PID 4 is the kernel. Run 'netsh http show servicestate' to see which HTTP.sys URL reservation (IIS, WinRM, a service) holds the port."
                    : $"Identify the owner with 'Get-Process -Id {pid}' and stop or reconfigure it yourself, or choose another port.");
            if (reservation is not null)
                next.Add($"The port is also inside reserved range {reservation}; moving the other program will not free it for your app.");
            // Only HTTP.sys over TCP was measured; UDP rows of PID 4 keep the general rule.
            string expected = protocol == "TCP" && pids.Contains(SystemPid)
                ? "If HTTP.sys holds the port, a bind to the same address is expected to fail with 10013 (WSAEACCES, 'access permissions')."
                : "A bind to the same address is expected to fail with 10048 (WSAEADDRINUSE) unless both sockets opt into sharing with SO_REUSEADDR.";
            return Result(Verdict.InUse,
                $"{protocol} {Format(wanted, port)} is already bound by {Owners(blocking.Select(x => x.Row))}. {expected}",
                blocking, reservation);
        }
        if (reservation is not null)
        {
            next.Add($"Choose a port outside {reservation.Start}–{reservation.End}. Hyper-V, WSL, Docker or winnat reserve such ranges, often at startup, and they can move after a reboot.");
            next.Add($"Confirm with 'netsh interface {(wanted.AddressFamily == AddressFamily.InterNetworkV6 ? "ipv6" : "ipv4")} show excludedportrange protocol={protocol.ToLowerInvariant()}'. Changing reservations requires an administrator and can break the service that owns them.");
            return Result(Verdict.Reserved,
                $"{protocol} port {port} is inside the Windows excluded port range {reservation}. A bind is expected to fail with 10013 (WSAEACCES, 'access permissions') even though no program is listening.",
                [], reservation);
        }
        if (dualModeCandidates.Length > 0)
        {
            var pair = onPort.Where(x => IsTcpListener(x.Row) && IsWildcard(x.Address!) && dualModeCandidates.Any(c => c.Row.ProcessId == x.Row.ProcessId)).ToArray();
            next.Add("If the bind fails with 10048, the other program holds two separate wildcard sockets; choose another port. If it succeeds, two programs share the port; check which one receives your connections.");
            next.Add($"Identify the other program with 'Get-Process -Id {dualModeCandidates[0].Row.ProcessId}'.");
            return Result(Verdict.Unknown,
                $"{protocol} {Format(wanted, port)} is listed for {Owners(pair.Select(x => x.Row))}, together with the wildcard of the other address family. That is how netstat shows one dual-mode [::] socket, which Windows lets a new wildcard bind share; two separate wildcard sockets look the same and would block with 10048. A snapshot cannot tell them apart.",
                pair, null);
        }
        if (partial.Length > 0)
        {
            string where = string.Join(", ", partial.Select(x => x.Row.Local).Distinct());
            bool underWildcard = !IsWildcard(wanted);
            next.Add(underWildcard
                ? $"If the bind fails with 10013, the other socket uses SO_EXCLUSIVEADDRUSE or runs under another account; choose another port. If it succeeds, {Format(wanted, port)} traffic reaches your server while other addresses still reach {where}."
                : $"If the bind fails with 10048, your server requests exclusive use; choose another port. If it succeeds, traffic to {where} still reaches the other program.");
            next.Add(partial.Any(x => x.Row.ProcessId == SystemPid)
                ? "PID 4 is the kernel. Run 'netsh http show servicestate' to see which HTTP.sys URL reservation (IIS, WinRM, a service) holds the port."
                : $"Identify the other program with 'Get-Process -Id {partial[0].Row.ProcessId}'.");
            return Result(Verdict.Unknown,
                $"{protocol} port {port} is already bound on {where} by {Owners(partial.Select(x => x.Row))}. Windows lets a specific address and a wildcard share a port unless an exclusive socket is involved, so the bind outcome depends on socket options a snapshot cannot see.",
                partial, null);
        }
        if (lingering.Length > 0)
        {
            next.Add("Wait for TIME_WAIT/closing rows to clear and take a new snapshot, or check whether the server sets SO_REUSEADDR.");
            return Result(Verdict.Unknown,
                $"Port {port} appears only as the local port of non-listening TCP rows ({string.Join(", ", lingering.Select(x => x.Row.State).Distinct())}). Whether they block a new listener depends on socket options.",
                lingering, null);
        }
        var otherFamily = onPort.Where(x => x.Address!.AddressFamily != wanted.AddressFamily).ToArray();
        // If this bind is [::] and the app enables dual-mode, it also claims the IPv4 port. Whether it does is app-specific.
        var dualModeRisk = otherFamily.Where(x => wanted.Equals(IPAddress.IPv6Any) && Bound(x.Row)).ToArray();
        if (dualModeRisk.Length > 0)
        {
            next.Add("If your server opens [::] in dual-mode it also needs the IPv4 port; bind [::] as IPv6-only or choose another port.");
            return Result(Verdict.Unknown,
                $"No IPv6 socket holds port {port}, but {string.Join(", ", dualModeRisk.Select(x => x.Row.Local).Distinct())} ({Owners(dualModeRisk.Select(x => x.Row))}) holds the IPv4 side, which a dual-mode [::] server also tries to claim.",
                dualModeRisk, null);
        }
        if (otherFamily.Length > 0)
            limits.Add($"Rows in the other address family exist ({string.Join(", ", otherFamily.Select(x => x.Row.Local).Distinct())}); they do not block this family.");
        if (reservations is null)
        {
            next.Add($"Inspect reservations with 'netsh interface ipv4 show excludedportrange protocol={protocol.ToLowerInvariant()}' (and ipv6).");
            return Result(Verdict.Unknown,
                $"No overlapping {protocol} socket on port {port} was observed, but excluded port ranges were not inspected, so availability is unknown.",
                otherFamily, null);
        }
        next.Add("If the bind still fails, capture the exact error code: 10013 points to permissions or reservations, 10048 to another socket.");
        return Result(Verdict.NoConflictObserved,
            $"No overlapping {protocol} socket or {(administered is null ? "excluded range" : "range reserved by a program")} for port {port} was observed{(administered is null ? "" : ", only an administered exclusion")}. A bind is expected to succeed, but this does not prove availability.",
            otherFamily, null);

        Diagnosis Result(Verdict verdict, string summary, IEnumerable<(Endpoint Row, IPAddress? Address)> evidence, ExcludedRange? range) =>
            new(verdict, summary, evidence.Select(x => x.Row).ToArray(), range ?? reservation, next.AsReadOnly(), limits.AsReadOnly());
    }

    private static string Format(IPAddress address, int port) =>
        address.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{address}]:{port}" : $"{address}:{port}";

    /// <summary>Plain-text case report. Contains addresses, ports, PIDs and process names only; no user paths or remote hosts.</summary>
    public static string Report(Diagnosis d, DateTimeOffset observedAt, string request) =>
        $"Port Doctor report\nRequest: {request}\nSnapshot: {observedAt:O}\nVerdict: {d.Verdict} ({(d.IsObserved ? "observed" : "not decided by the snapshot")})\n\n{d.Summary}\n\n" +
        (d.Evidence.Count > 0 ? "Evidence:\n" + string.Join("\n", d.Evidence.Select(x => $"  {x.Protocol} {x.Local} -> {x.Remote} {x.State} PID {x.ProcessId}")) + "\n\n" : "") +
        (d.Reservation is not null ? $"Reserved range: {d.Reservation}\n\n" : "") +
        "Next safe checks:\n" + string.Join("\n", d.NextChecks.Select(x => "  - " + x)) + "\n\nLimits:\n" + string.Join("\n", d.Limits.Select(x => "  - " + x));
}
