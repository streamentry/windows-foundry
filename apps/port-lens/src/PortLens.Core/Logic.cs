using System.Globalization;

namespace PortLens.Core;

public sealed record Endpoint(string Protocol, string Local, string Remote, string State, int ProcessId, int Port);

public static class NetstatParser
{
    public static IReadOnlyList<Endpoint> Parse(string output)
    {
        var rows = new List<Endpoint>();
        using var reader = new StringReader(output);
        while (reader.ReadLine() is { } line)
        {
            var t = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < 4) continue;
            string protocol = t[0].ToUpperInvariant();
            if (protocol != "TCP" && protocol != "UDP") continue;
            if (protocol == "TCP" && t.Length < 5 || protocol == "UDP" && t.Length != 4) continue;
            if (!int.TryParse(t[^1], NumberStyles.None, CultureInfo.InvariantCulture, out int pid)) continue;
            int colon = t[1].LastIndexOf(':');
            if (colon < 0 || !int.TryParse(t[1].AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port > 65535) continue;
            string state = protocol == "TCP" ? string.Join(' ', t[3..^1]) : "";
            rows.Add(new(protocol, t[1], t[2], state, pid, port));
        }
        return rows.AsReadOnly();
    }
}
