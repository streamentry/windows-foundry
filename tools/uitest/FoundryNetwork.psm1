# Shared network watcher for Foundry UI drives. It records every TCP connection and UDP endpoint owned by the watched
# processes by polling the Windows IP Helper owner-PID tables (GetExtendedTcpTable and GetExtendedUdpTable, IPv4 and IPv6)
# on its own thread. It needs no admin rights.
#
# Limits (state them with any result): a connection that opens and closes within one poll interval can be missed; a
# connection is attributed only to a process that is watched (Watch-FoundryProcess), so a connection that closes before
# the process is watched is not seen; DNS lookups run in the Windows DNS Client service, not in the app; child processes
# are not watched. The watcher does not block the network.
#
# Import with: Import-Module (Join-Path $repo 'tools/uitest/FoundryNetwork.psm1') -Force
Set-StrictMode -Version Latest

if (-not ('FoundryNet.SocketWatcher' -as [type])) {
Add-Type -TypeDefinition @'
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;

namespace FoundryNet {
  public sealed class WatchedSocket {
    public string Protocol; public int Pid; public string Local; public string Remote; public string RemoteAddress; public string State; public DateTime FirstSeen;
    public override string ToString() { return Protocol + " pid " + Pid + " " + Local + " -> " + Remote + " " + State; }
  }

  /// <summary>Polls the IP Helper owner-PID tables and records every socket owned by a watched process id.</summary>
  public static class SocketWatcher {
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int af, int tableClass, uint reserved);
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedUdpTable(IntPtr table, ref int size, bool sort, int af, int tableClass, uint reserved);
    const int AF_INET = 2, AF_INET6 = 23, TCP_TABLE_OWNER_PID_ALL = 5, UDP_TABLE_OWNER_PID = 1;
    static readonly string[] States = { "", "CLOSED", "LISTEN", "SYN_SENT", "SYN_RCVD", "ESTABLISHED", "FIN_WAIT1", "FIN_WAIT2", "CLOSE_WAIT", "CLOSING", "LAST_ACK", "TIME_WAIT", "DELETE_TCB" };

    public static readonly ConcurrentDictionary<int, byte> Pids = new ConcurrentDictionary<int, byte>();
    static readonly ConcurrentDictionary<string, WatchedSocket> seen = new ConcurrentDictionary<string, WatchedSocket>();
    static volatile bool running;
    static Thread thread;
    public static long Polls;
    public static readonly System.Diagnostics.Stopwatch Clock = new System.Diagnostics.Stopwatch();
    public static string Error;

    public static void Start(int intervalMs) {
      running = true;
      Clock.Start();
      thread = new Thread(() => {
        while (running) {
          try { Poll(); Interlocked.Increment(ref Polls); }
          catch (Exception e) { Error = e.ToString(); running = false; }
          Thread.Sleep(intervalMs);
        }
      }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
      thread.Start();
    }
    public static void Stop() { running = false; if (thread != null) thread.Join(2000); Clock.Stop(); }
    public static double MeanPollMs { get { return Polls == 0 ? 0 : Clock.Elapsed.TotalMilliseconds / Polls; } }
    public static WatchedSocket[] Seen() { return new List<WatchedSocket>(seen.Values).ToArray(); }

    static byte[] Read(bool tcp, int af) {
      int size = 0;
      for (int attempt = 0; attempt < 8; attempt++) {
        IntPtr buffer = size == 0 ? IntPtr.Zero : Marshal.AllocHGlobal(size);
        try {
          uint rc = tcp ? GetExtendedTcpTable(buffer, ref size, false, af, TCP_TABLE_OWNER_PID_ALL, 0)
                        : GetExtendedUdpTable(buffer, ref size, false, af, UDP_TABLE_OWNER_PID, 0);
          if (rc == 0 && buffer != IntPtr.Zero) { var bytes = new byte[size]; Marshal.Copy(buffer, bytes, 0, size); return bytes; }
          if (rc != 122) throw new InvalidOperationException((tcp ? "GetExtendedTcpTable" : "GetExtendedUdpTable") + " failed: " + rc);
          size += 4096; // ERROR_INSUFFICIENT_BUFFER: the table grew; retry with the size reported plus headroom.
        } finally { if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer); }
      }
      throw new InvalidOperationException("Socket table kept growing");
    }

    static int Port(byte[] b, int at) { return (b[at] << 8) | b[at + 1]; }
    static string V4(byte[] b, int at) { return new IPAddress(BitConverter.ToUInt32(b, at)).ToString(); }
    static string V6(byte[] b, int at, uint scope) {
      var raw = new byte[16]; Array.Copy(b, at, raw, 0, 16);
      return new IPAddress(raw, scope).ToString();
    }

    static void Add(string protocol, int pid, string localAddress, int localPort, string remoteAddress, int remotePort, string state) {
      if (!Pids.ContainsKey(pid)) return;
      string local = (localAddress.Contains(":") ? "[" + localAddress + "]" : localAddress) + ":" + localPort;
      string remote = remoteAddress == null ? "*" : (remoteAddress.Contains(":") ? "[" + remoteAddress + "]" : remoteAddress) + ":" + remotePort;
      string key = protocol + "|" + pid + "|" + local + "|" + remote;
      seen.GetOrAdd(key, _ => new WatchedSocket { Protocol = protocol, Pid = pid, Local = local, Remote = remote, RemoteAddress = remoteAddress, State = state, FirstSeen = DateTime.UtcNow });
    }

    static void Poll() {
      // MIB_TCPROW_OWNER_PID: state, local addr, local port, remote addr, remote port, pid (6 DWORDs).
      var t4 = Read(true, AF_INET); int n = BitConverter.ToInt32(t4, 0);
      for (int i = 0; i < n; i++) {
        int r = 4 + i * 24;
        Add("TCP", BitConverter.ToInt32(t4, r + 20), V4(t4, r + 4), Port(t4, r + 8), V4(t4, r + 12), Port(t4, r + 16), States[Math.Min(BitConverter.ToInt32(t4, r), 12)]);
      }
      // MIB_TCP6ROW_OWNER_PID: local addr[16], scope, port, remote addr[16], scope, port, state, pid (56 bytes).
      var t6 = Read(true, AF_INET6); n = BitConverter.ToInt32(t6, 0);
      for (int i = 0; i < n; i++) {
        int r = 4 + i * 56;
        Add("TCP", BitConverter.ToInt32(t6, r + 52), V6(t6, r, BitConverter.ToUInt32(t6, r + 16)), Port(t6, r + 20),
            V6(t6, r + 24, BitConverter.ToUInt32(t6, r + 40)), Port(t6, r + 44), States[Math.Min(BitConverter.ToInt32(t6, r + 48), 12)]);
      }
      // MIB_UDPROW_OWNER_PID: local addr, local port, pid (12 bytes).
      var u4 = Read(false, AF_INET); n = BitConverter.ToInt32(u4, 0);
      for (int i = 0; i < n; i++) { int r = 4 + i * 12; Add("UDP", BitConverter.ToInt32(u4, r + 8), V4(u4, r), Port(u4, r + 4), null, 0, ""); }
      // MIB_UDP6ROW_OWNER_PID: local addr[16], scope, port, pid (28 bytes).
      var u6 = Read(false, AF_INET6); n = BitConverter.ToInt32(u6, 0);
      for (int i = 0; i < n; i++) { int r = 4 + i * 28; Add("UDP", BitConverter.ToInt32(u6, r + 24), V6(u6, r, BitConverter.ToUInt32(u6, r + 16)), Port(u6, r + 20), null, 0, ""); }
    }
  }
}
'@
}

function Start-FoundrySocketWatch {
  <# Starts the poller on its own thread. Call once per drive. Processes are added with Watch-FoundryProcess. #>
  param([ValidateRange(1, 1000)][int]$IntervalMs = 5)
  [FoundryNet.SocketWatcher]::Start($IntervalMs)
}

function Watch-FoundryProcess {
  <# Attributes the sockets of this process id from now on. Watch a process before it starts to see its first connections. #>
  param([Parameter(Mandatory)][int]$Id)
  [FoundryNet.SocketWatcher]::Pids[$Id] = 0
}

function Stop-FoundrySocketWatch {
  <# Stops the poller and throws if it failed, so a failed watch is never reported as "no traffic". #>
  [FoundryNet.SocketWatcher]::Stop()
  if ([FoundryNet.SocketWatcher]::Error) { throw "The socket watcher failed: $([FoundryNet.SocketWatcher]::Error)" }
}

function Unwatch-FoundryProcess {
  <# Stops attributing sockets to this process id from now on. Sockets already recorded are kept. #>
  param([Parameter(Mandatory)][int]$Id)
  [void][FoundryNet.SocketWatcher]::Pids.TryRemove($Id, [ref]$null)
}

function Get-FoundrySockets {
  <# Returns the sockets recorded for one process id (every process when -ProcessId is 0). Each has Protocol, Pid, Local,
     Remote, RemoteAddress (null for UDP), State and FirstSeen; ToString() gives "TCP pid N local -> remote STATE". #>
  param([int]$ProcessId = 0)
  $all = @([FoundryNet.SocketWatcher]::Seen())
  if ($ProcessId -eq 0) { return $all }
  @($all | Where-Object { $_.Pid -eq $ProcessId })
}

function Get-FoundryWatchStats {
  [pscustomobject]@{
    Polls = [FoundryNet.SocketWatcher]::Polls
    MeanPollMs = [math]::Round([FoundryNet.SocketWatcher]::MeanPollMs, 2)
    Error = [FoundryNet.SocketWatcher]::Error
  }
}

Export-ModuleMember -Function Start-FoundrySocketWatch, Watch-FoundryProcess, Unwatch-FoundryProcess, Stop-FoundrySocketWatch, Get-FoundrySockets, Get-FoundryWatchStats
