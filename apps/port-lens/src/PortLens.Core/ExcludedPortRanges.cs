using System.Globalization;
using System.Net.Sockets;

namespace PortLens.Core;

/// <summary>A Windows TCP/UDP port exclusion range (reserved by Hyper-V, WSL, Docker, winnat or an administrator).</summary>
public sealed record ExcludedRange(string Protocol, AddressFamily Family, int Start, int End, bool Administered)
{
    public bool Contains(int port) => port >= Start && port <= End;
    public override string ToString() =>
        $"{Protocol} {(Family == AddressFamily.InterNetworkV6 ? "IPv6" : "IPv4")} {Start}–{End}{(Administered ? " (administered)" : "")}";
}

/// <summary>
/// Parses <c>netsh interface ipv4|ipv6 show excludedportrange protocol=tcp|udp</c>. Protocol and family come from the
/// command that was run, not from (localized) header text. Rows are "start end" with an optional trailing "*".
/// </summary>
public static class ExcludedPortRangeParser
{
    public static IReadOnlyList<ExcludedRange> Parse(string output, string protocol, AddressFamily family)
    {
        if (protocol is not ("TCP" or "UDP")) throw new ArgumentException("Protocol must be TCP or UDP.", nameof(protocol));
        if (family is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6))
            throw new ArgumentException("Family must be IPv4 or IPv6.", nameof(family));
        var ranges = new List<ExcludedRange>();
        using var reader = new StringReader(output);
        while (reader.ReadLine() is { } line)
        {
            var t = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length is < 2 or > 3 || t.Length == 3 && t[2] != "*") continue;
            if (!int.TryParse(t[0], NumberStyles.None, CultureInfo.InvariantCulture, out int start) ||
                !int.TryParse(t[1], NumberStyles.None, CultureInfo.InvariantCulture, out int end)) continue;
            if (start is < 1 or > 65535 || end < start || end > 65535) continue;
            ranges.Add(new(protocol, family, start, end, t.Length == 3));
        }
        return ranges.AsReadOnly();
    }
}
