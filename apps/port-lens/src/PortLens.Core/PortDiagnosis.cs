using System.Net;
using System.Net.Sockets;

namespace PortLens.Core;

public sealed record Diagnosis(string Summary, IReadOnlyList<Endpoint> Evidence, IReadOnlyList<string> Limits);

public static class PortDiagnosis
{
    private static IPAddress? Address(string endpoint)
    {
        int colon = endpoint.LastIndexOf(':');
        if (colon < 1) return null;
        string value = endpoint[..colon].Trim('[', ']');
        return IPAddress.TryParse(value, out var address) ? address : null;
    }

    public static Diagnosis Analyze(IEnumerable<Endpoint> rows, string protocol, string target, int port, bool connect)
    {
        if (protocol is not ("TCP" or "UDP") || port is < 1 or > 65535 || !IPAddress.TryParse(target, out var wanted))
            throw new ArgumentException("Choose TCP or UDP, a numeric IP address and port 1–65535.");
        if (!IPAddress.IsLoopback(wanted) && !wanted.Equals(IPAddress.Any) && !wanted.Equals(IPAddress.IPv6Any))
            throw new ArgumentException("This diagnostic supports loopback and wildcard addresses only.");
        if (connect && (wanted.Equals(IPAddress.Any) || wanted.Equals(IPAddress.IPv6Any) || protocol == "UDP"))
            throw new ArgumentException("Connect diagnosis supports TCP to a specific loopback address.");
        var candidates = rows.Where(r => r.Protocol == protocol && r.Port == port).ToArray();
        bool Match(Endpoint row)
        {
            var address = Address(row.Local);
            return address is not null && address.AddressFamily == wanted.AddressFamily &&
                (wanted.Equals(IPAddress.Any) || wanted.Equals(IPAddress.IPv6Any) || address.Equals(wanted) ||
                 address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any));
        }
        var matched = candidates.Where(Match).ToArray();
        var listening = matched.Where(r => r.State.Equals("LISTENING", StringComparison.OrdinalIgnoreCase)).ToArray();
        var limits = new List<string>
        {
            "Snapshot only; no active connection, bind attempt or process termination was performed.",
            "Permissions, excluded port ranges, socket reuse, firewall, WSL/container forwarding and changes since snapshot may affect results.",
            "Localized TCP states other than recognized LISTENING are not assumed to prove a listener."
        };
        if (candidates.Any(r => Address(r.Local)?.AddressFamily != wanted.AddressFamily))
            limits.Add("Other address-family rows exist; dual-stack behavior or IPv4/IPv6 mismatch is possible, not proven.");
        string summary = connect
            ? listening.Length > 0 ? "A matching TCP listener was observed. Connectivity is not proven." :
                matched.Length > 0 ? "Matching TCP endpoint observed, but no recognized listener. Cause unknown." :
                "No matching TCP endpoint in snapshot. Check server/address family; cause unknown."
            : matched.Length > 0 ? "A matching endpoint was observed. It may conflict with binding; exact socket options are unknown." :
                "No matching endpoint observed. This does not prove the port is available; excluded ranges and permissions remain unknown.";
        return new(summary, candidates, limits.AsReadOnly());
    }
}
