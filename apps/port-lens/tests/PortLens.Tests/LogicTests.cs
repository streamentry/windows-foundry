using PortLens.Core;
using Xunit;

namespace PortLens.Tests;

public class LogicTests
{
    [Fact]
    public void ParsesTcpUdpAndIpv6()
    {
        var rows = NetstatParser.Parse("Active Connections\n TCP 127.0.0.1:8080 0.0.0.0:0 LISTENING 123\n UDP [::]:5353 *:* 456\n TCP [::1]:443 [::1]:1000 ESTABLISHED 7");
        Assert.Equal(3, rows.Count);
        Assert.Equal(8080, rows[0].Port);
        Assert.Equal(123, rows[0].ProcessId);
        Assert.Equal(5353, rows[1].Port);
        Assert.Equal("UDP", rows[1].Protocol);
        Assert.Equal(443, rows[2].Port);
    }
    [Fact]
    public void PreservesStateAndRejectsInvalidRows()
    {
        var row = Assert.Single(NetstatParser.Parse("TCP 0.0.0.0:80 0.0.0.0:0 EN ECOUTE 42\nUDP invalid *:* 1\nTCP 0.0.0.0:99999 x WAIT 2\nUDP 0.0.0.0:53 *:* -1\nheader"));
        Assert.Equal("EN ECOUTE", row.State);
        Assert.Equal(42, row.ProcessId);
    }
    [Fact]
    public void HandlesEmptyOutput() => Assert.Empty(NetstatParser.Parse(""));
}
