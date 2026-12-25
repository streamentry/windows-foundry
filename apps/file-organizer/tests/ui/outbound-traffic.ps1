<#
Release checklist item 3.2 (docs/releases/file-organizer.md): watch the real app's network use during launch, use and recovery.

Drives the published Invoice Inbox exe, or with -AppUserModelId the app of an installed MSIX package, through UI Automation on a synthetic inbox and records every TCP connection
and UDP endpoint owned by the app's process while it runs. The watcher reads the Windows IP Helper tables
(GetExtendedTcpTable / GetExtendedUdpTable, IPv4 and IPv6) in a loop on its own thread, sleeping 5 ms between reads,
and records the measured mean interval; it needs no admin rights.

Flow, every step through the app's window:
  1. Launch; read the invoices (Invoices). The inbox holds text invoices plus synthetic PDF and scanned invoices
     (-Pdfs and -Scans, 2 of each by default), which the app reads through Windows OCR. Confirm the text invoices,
     check that OCR pre-filled the first PDF, file the confirmed text invoices (Filed\YYYY-MM), save the handoff CSV,
     save the reconciliation CSV; close the window. The PDFs and scans are never confirmed here, so they stay unfiled
     until step 3.
  2. Relaunch; Undo batches undoes the invoice filing; close.
  3. Relaunch; Preview, Move, then Undo batches; close.
  4. Relaunch; Undo batches has nothing left to restore; wait 10 s idle; close.
After step 4 every file must be back at its original path with its original SHA-256, and both CSV files must exist.

A positive control runs first: the watcher must see a loopback TCP connection that this script opens and holds for
200 ms in its own process. If it cannot, the run fails instead of reporting "no traffic".

Expected result for a build without telemetry values (FoundryTelemetryEndpoint/Key unset, the default for a local or
pull-request build): no socket at all. A build with telemetry values is expected to connect only to its telemetry
endpoint; pass -AllowRemote with that host's addresses to accept exactly those.

Limits (state them with any result): a connection that opens and closes within one poll interval can be missed; the
watcher learns the app's process id when its window appears, so a connection that closes before then is not attributed; DNS
lookups run in the Windows DNS Client service, not in the app, so they are not attributed; connections of child processes
of the app (for example a WebView2 host) are not attributed, because only the app's own process id is watched; this does not
block the network, so it is not the offline (networking blocked) check of item 3.1.

The app keeps its journal in %LOCALAPPDATA%\WindowsFoundry\file-organizer\move-journal (one folder per inbox), or for an
installed package in its LocalCache; InvoiceJournal.psm1 searches both. Confirming an
invoice can add its supplier to supplier-memory.tsv in the same folder when the document carries sender keys; these
plain-text fixtures carry none.
The script removes only the journal folder of its own temporary inbox, and only after a pass.

With -AppUserModelId the exe is the app of an installed MSIX package (tools/msix-smoke.ps1 -Drive passes it). The test
flavor has no telemetry endpoint, so no socket is expected. Without it, the published exe is driven.

-StandardUser (item 3.2 as a standard user): every launch runs as a temporary local account that is not an administrator. The
account is created for this run with a random password that is kept in memory and never printed. Each launch is checked to
belong to that account, and the move journal must be in the account's own %LOCALAPPDATA% (or, for a package, its LocalCache).
The account, its profile and what it was given are removed afterwards; the sandbox is kept when the run fails. It needs an
elevated session. Two forms:
  - published exe (no -AppUserModelId): the exe is copied to a folder that account can run from, and the inbox and sandbox
    are in a folder it can modify. outbound-traffic-standard-user.ps1 calls this form, so ui-capture.yml can run it.
  - installed package (-AppUserModelId, as tools/msix-smoke.ps1 -Drive passes it): the package installed for the
    administrator is registered for the account from its installed folder, dependencies first, before the first launch;
    every launch is activated in the account's own logon session, so the app has its package identity. The registration
    is removed afterwards. outbound-traffic-installed-standard-user.ps1 calls this form.

Usage: powershell -File outbound-traffic.ps1 -Exe <FileOrganizer.App.exe> [-AppUserModelId <PackageFamilyName>!App] [-StandardUser] [-Invoices 6] [-Pdfs 2] [-Scans 2] [-AllowRemote 203.0.113.7] [-Out <folder>]
Exit code 0 means every check passed; the summary is written to <Out>\outbound-traffic.json, or to
<Out>\outbound-traffic-standard-user.json with -StandardUser, so the two modes can share one output folder (a smoke run
with both drives overwrote one summary with the other before this).
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$AppUserModelId = '',
  [int]$Invoices = 6,
  [int]$Pdfs = 2,
  [int]$Scans = 2,
  [string[]]$AllowRemote = @(),
  [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'invoice-traffic-ui'),
  [switch]$StandardUser
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $repo 'tools\uitest\FoundryAccount.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'InvoiceJournal.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'InvoiceFixtures.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

Add-Type -TypeDefinition @'
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;

namespace InvoiceTraffic {
  public sealed class Socket {
    public string Protocol; public int Pid; public string Local; public string Remote; public string State; public DateTime FirstSeen;
    public string RemoteAddress;
    public override string ToString() { return Protocol + " pid " + Pid + " " + Local + " -> " + Remote + " " + State; }
  }

  /// <summary>Polls the IP Helper owner-PID tables and records every socket owned by a watched process id.</summary>
  public static class Watcher {
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int af, int tableClass, uint reserved);
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedUdpTable(IntPtr table, ref int size, bool sort, int af, int tableClass, uint reserved);
    const int AF_INET = 2, AF_INET6 = 23, TCP_TABLE_OWNER_PID_ALL = 5, UDP_TABLE_OWNER_PID = 1;
    static readonly string[] States = { "", "CLOSED", "LISTEN", "SYN_SENT", "SYN_RCVD", "ESTABLISHED", "FIN_WAIT1", "FIN_WAIT2", "CLOSE_WAIT", "CLOSING", "LAST_ACK", "TIME_WAIT", "DELETE_TCB" };

    public static readonly ConcurrentDictionary<int, byte> Pids = new ConcurrentDictionary<int, byte>();
    static readonly ConcurrentDictionary<string, Socket> seen = new ConcurrentDictionary<string, Socket>();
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
    public static Socket[] Seen() { return new List<Socket>(seen.Values).ToArray(); }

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
      bool v6 = localAddress.Contains(":");
      string local = (v6 ? "[" + localAddress + "]" : localAddress) + ":" + localPort;
      string remote = remoteAddress == null ? "*" : (v6 ? "[" + remoteAddress + "]" : remoteAddress) + ":" + remotePort;
      string key = protocol + "|" + pid + "|" + local + "|" + remote;
      seen.GetOrAdd(key, _ => new Socket { Protocol = protocol, Pid = pid, Local = local, Remote = remote, RemoteAddress = remoteAddress, State = state, FirstSeen = DateTime.UtcNow });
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

$sha = [Security.Cryptography.SHA256]::Create()
function Get-Hash([string]$path) { [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($path))) }
$expected = @{}
$journalRoots = @()
$journalName = ''
$account = $null
$workspace = $null
$session = $null
$registration = $null
$cleanupFailure = $null
$sandbox = ''
$inbox = ''
$runAs = [ordered]@{ standardUser = [bool]$StandardUser }

$log = [Collections.Generic.List[object]]::new()
function Write-Step([string]$step, [hashtable]$data = @{}) {
  $entry = [ordered]@{ step = $step; at = (Get-Date).ToString('o'); socketsSoFar = @([InvoiceTraffic.Watcher]::Seen()).Count }
  foreach ($k in $data.Keys) { $entry[$k] = $data[$k] }
  $log.Add($entry)
  Write-Host ("{0}: {1}" -f $step, (($entry.GetEnumerator() | Where-Object Key -ne 'at' | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ', '))
}

function Get-Journal { Find-InvoiceJournal -Roots $journalRoots -Name $journalName }

function Open-App {
  if ($account -and $AppUserModelId) {
    # The installed app is activated in the account's own logon session (its worker), so it has that account's package identity.
    $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId -TimeoutSeconds 120 -Activate {
      $runAs['activation'] = Invoke-FoundryPackageActivation -AppUserModelId $AppUserModelId -Exe $Exe -Session $session
    }
    $processUser = Get-FoundryProcessUser -ProcessId $app.Process.Id
    $runAs['processUser'] = $processUser
    if ($processUser -ne $account.Name) { Stop-FoundryApp $app; throw "The app runs as '$processUser', not as $($account.Name)" }
  } elseif ($account) {
    # The temporary account's own profile folders, so the app writes there and not into the runner's.
    $userTemp = Join-Path $account.LocalAppData 'Temp'
    $userRoaming = Join-Path $account.Profile 'AppData\Roaming'
    $environment = @{ USERPROFILE = $account.Profile; LOCALAPPDATA = $account.LocalAppData; APPDATA = $userRoaming; TEMP = $userTemp; TMP = $userTemp }
    $app = Start-FoundryApp -Exe $Exe -Credential $account.Credential -WorkingDirectory $workspace.AppDir -Environment $environment -TimeoutSeconds 120
    $processUser = Get-FoundryProcessUser -ProcessId $app.Process.Id
    $runAs['processUser'] = $processUser
    if ($processUser -ne $account.Name) { Stop-FoundryApp $app; throw "The app runs as '$processUser', not as $($account.Name)" }
  } else {
    $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  }
  # GitHub's runner opens a 754 px window, where the overflow menu hides Recovery, Scan and Move. Maximize it, as the other drives do.
  Maximize-FoundryWindow $app
  [InvoiceTraffic.Watcher]::Pids[$app.Process.Id] = 0
  Set-FoundryValue $app 'Folder' $inbox
  $app
}

function Close-App($app) {
  # Close the window as a user does, so shutdown work (for example a final usage-statistics flush) runs and is watched.
  [void]$app.Process.CloseMainWindow()
  if (-not $app.Process.WaitForExit(15000)) { Stop-Process -Id $app.Process.Id -Force; throw 'The app did not close within 15 s' }
  Start-Sleep -Milliseconds 200
}

function Wait-Enabled($app, [string]$id, [int]$timeoutMs = 60000) {
  $e = Find-FoundryElement $app $id
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not $e.Current.IsEnabled) {
    if ($clock.ElapsedMilliseconds -gt $timeoutMs) { throw "$id stayed disabled for $timeoutMs ms" }
    Start-Sleep -Milliseconds 50
  }
}

function Wait-Until([scriptblock]$condition, [string]$what, [int]$timeoutMs = 60000) {
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not (& $condition)) {
    if ($clock.ElapsedMilliseconds -gt $timeoutMs) { throw "Timed out waiting for $what" }
    Start-Sleep -Milliseconds 50
  }
}

function Confirm-Dialog($app) { Invoke-FoundryButton $app 'PrimaryButton' }
function Get-Files([string]$filter) { @(Get-ChildItem -LiteralPath $inbox -Recurse -File -Filter $filter) }

function Test-Placement {
  <# Every synthetic file back at its original path with its original content. #>
  foreach ($name in $expected.Keys) {
    $path = Join-Path $inbox $name
    if (-not [IO.File]::Exists($path)) { throw "$name is not back at $path" }
    if ((Get-Hash $path) -ne $expected[$name]) { throw "$name changed content" }
  }
  $extra = @(Get-ChildItem -LiteralPath $inbox -Recurse -File | Where-Object { -not $expected.ContainsKey($_.Name) -and $_.Extension -ne '.csv' })
  if ($extra.Count) { throw "Unexpected files in the inbox: $($extra.FullName -join ', ')" }
}

$result = 'failed'
$failure = $null
$app = $null
$control = $null
[InvoiceTraffic.Watcher]::Start(5)
try {
  if ($StandardUser) {
    Assert-FoundryElevated -Reason 'This drive creates a standard user account, so it'
    $tag = [Guid]::NewGuid().ToString('N').Substring(0, 8)
    $account = New-FoundryStandardAccount -Tag $tag
    $runAs['account'] = $account.Name
    $runAs['profileBeforeFirstLaunch'] = [bool](Test-Path -LiteralPath $account.Profile)
    if ($AppUserModelId) {
      # The installed app runs from its own folder, which the account can read, so only the sandbox is made. The package is
      # registered for the account before its first launch; the finally block removes that registration.
      $workspace = New-FoundryAccountSandbox -Tag $tag -Account $account.Name -Prefix 'FoundryOutbound'
      $sandbox = $workspace.Root
      $inbox = Join-Path $workspace.Work 'inbox'
      $session = Start-FoundryAccountSession -Account $account -Sandbox $workspace
      $registration = Register-FoundryPackageForAccount -AppUserModelId $AppUserModelId -Session $session
      $runAs['registeredForAccount'] = $registration.Registered
      if (-not $registration.Ok) { throw "Registering the package for $($account.Name) failed: $($registration.Error)" }
      $runAs['profileAfterRegistration'] = [bool](Test-Path -LiteralPath $account.Profile)
    } else {
      # The app copy and the sandbox live in ProgramData: the account reads the copy and modifies the sandbox.
      $workspace = New-FoundryAccountWorkspace -Exe $Exe -Tag $tag -Account $account.Name -Prefix 'FoundryOutbound'
      $Exe = $workspace.Exe
      $runAs['exeCopy'] = $Exe
      $sandbox = $workspace.Root
      $inbox = Join-Path $workspace.Work 'inbox'
    }
  } else {
    # Not under %TEMP% or %LOCALAPPDATA%: writes there by an MSIX-installed app are redirected into its package.
    $sandbox = Join-Path $env:USERPROFILE ('invoice-traffic-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
    $inbox = Join-Path $sandbox 'inbox'
  }
  New-Item -ItemType Directory -Force -Path $inbox | Out-Null
  $inbox = (Get-Item $inbox).FullName

  # Synthetic invoices with every field labeled (so each one can be confirmed as pre-filled) plus plain documents for the move.
  for ($i = 1; $i -le $Invoices; $i++) {
    $name = 'invoice-{0:D3}.txt' -f $i
    [IO.File]::WriteAllText((Join-Path $inbox $name), "Supplier: Offline Check Supplier $i`nInvoice ID: OC-$i`nDate: 2026-11-$('{0:D2}' -f $i)`nCurrency: EUR`nTotal: $($i * 10).25`n")
  }
  for ($i = 1; $i -le 20; $i++) { [IO.File]::WriteAllText((Join-Path $inbox ('note-{0:D3}.md' -f $i)), "Synthetic note $i`n$([Guid]::NewGuid())") }
  # Synthetic PDF and scanned invoices with new numbers, so no two invoices match. Their names sort after the text
  # invoices, so the confirm loop reaches the text invoices first.
  for ($i = 1; $i -le $Pdfs; $i++) {
    New-SyntheticPdf -Path (Join-Path $inbox ('ocr-pdf-{0:D2}.pdf' -f $i)) -Lines (Get-SyntheticInvoiceLines -Number ($Invoices + $i))
  }
  for ($i = 1; $i -le $Scans; $i++) {
    New-SyntheticScan -Path (Join-Path $inbox ('ocr-scan-{0:D2}.png' -f $i)) -Lines (Get-SyntheticInvoiceLines -Number ($Invoices + $Pdfs + $i))
  }
  foreach ($f in Get-ChildItem -LiteralPath $inbox -File) { $expected[$f.Name] = Get-Hash $f.FullName }

  # The move journal is under the exe's %LOCALAPPDATA% (the account's own in standard-user mode) or, for an installed package,
  # its LocalCache.
  $journalRoots = @(Get-InvoiceJournalRoots -AppUserModelId $AppUserModelId -UserLocalAppData $(if ($account) { $account.LocalAppData } else { '' }))
  $journalName = Get-InvoiceJournalName -Inbox $inbox
  $existingJournal = Get-Journal
  if ($existingJournal) { throw "A journal already exists for the temporary inbox: $existingJournal" }

  # 0. Positive control: the watcher must see a short loopback connection in this process.
  [InvoiceTraffic.Watcher]::Pids[$PID] = 0
  $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
  $listener.Start()
  $client = [Net.Sockets.TcpClient]::new()
  $client.Connect([Net.IPAddress]::Loopback, $listener.LocalEndpoint.Port)
  $accepted = $listener.AcceptTcpClient()
  Start-Sleep -Milliseconds 200
  $accepted.Close(); $client.Close(); $listener.Stop()
  [void][InvoiceTraffic.Watcher]::Pids.TryRemove($PID, [ref]$null)
  $control = @([InvoiceTraffic.Watcher]::Seen() | Where-Object { $_.Pid -eq $PID -and $_.Protocol -eq 'TCP' -and $_.State -eq 'ESTABLISHED' }).Count
  if ([InvoiceTraffic.Watcher]::Error) { throw "Watcher failed: $([InvoiceTraffic.Watcher]::Error)" }
  if ($control -lt 2) { throw "Positive control failed: the watcher saw $control of the 2 ends of a 200 ms loopback connection" }
  Write-Step 'positive-control' @{ seen = $control }

  # 1. Read, confirm and file the invoices; save both CSV files.
  $app = Open-App
  Write-Step 'launched' @{ startupMs = $app.StartupMs; processUser = $runAs['processUser'] }
  Invoke-FoundryButton $app 'Invoices'
  Wait-Enabled $app 'Invoices'
  for ($i = 0; $i -lt $Invoices; $i++) {
    Wait-Enabled $app 'ConfirmButton' 10000
    Invoke-FoundryButton $app 'ConfirmButton'
  }
  if ($Pdfs + $Scans -gt 0) {
    # The form now shows the first PDF or scan, the next unconfirmed row. Windows OCR must have pre-filled its total;
    # the drive does not confirm it, so the PDFs and scans stay unfiled until the Move in step 3.
    Wait-Enabled $app 'ConfirmButton'
    Wait-Until { (Get-FoundryValue $app 'TotalBox').Trim().Length -gt 0 } 'the OCR total of the first PDF or scan' 15000
    Write-Step 'ocr-prefilled' @{ total = (Get-FoundryValue $app 'TotalBox'); expectedTotal = (Get-SyntheticInvoiceTotal ($Invoices + 1)) }
  }
  Wait-Enabled $app 'FileInvoices'
  Write-Step 'invoices-confirmed' @{ status = (Get-FoundryValue $app 'Status') }
  Invoke-FoundryButton $app 'FileInvoices'
  Confirm-Dialog $app
  # Filing renames each invoice to "YYYY-MM-DD Supplier ID.txt" under Filed\YYYY-MM.
  Wait-Until { (Get-Files '*.txt' | Where-Object { $_.DirectoryName -ne $inbox }).Count -eq $Invoices } 'every invoice to be filed'
  Wait-Enabled $app 'Handoff'
  Write-Step 'invoices-filed' @{ filed = (Get-Files '*.txt' | Where-Object { $_.DirectoryName -ne $inbox }).Count }
  Invoke-FoundryButton $app 'Handoff'
  Confirm-Dialog $app
  Wait-Until { (Get-Files 'invoice-handoff-*.csv').Count -eq 1 } 'the handoff CSV'
  Wait-Enabled $app 'Export'
  Invoke-FoundryButton $app 'Export'
  Confirm-Dialog $app
  Wait-Until { (Get-Files 'invoice-reconciliation-*.csv').Count -eq 1 } 'the reconciliation CSV'
  Wait-Enabled $app 'Recovery'
  Write-Step 'csv-saved'
  Close-App $app

  # 2. Relaunch; undo the invoice filing.
  $app = Open-App
  Invoke-FoundryButton $app 'Recovery'
  Confirm-Dialog $app
  Wait-Until { (Get-Files 'invoice-*.txt' | Where-Object { $_.DirectoryName -eq $inbox }).Count -eq $Invoices } 'the invoice filing to be undone'
  Wait-Enabled $app 'Recovery'
  Write-Step 'filing-undone'
  Close-App $app

  # 3. Relaunch; preview, move, undo.
  $app = Open-App
  Invoke-FoundryButton $app 'Scan'
  Wait-Enabled $app 'Move'
  Invoke-FoundryButton $app 'Move'
  Confirm-Dialog $app
  Wait-Until { -not (Get-Files '*' | Where-Object { $_.DirectoryName -eq $inbox -and $_.Extension -ne '.csv' }) } 'every file to move'
  Wait-Enabled $app 'Recovery'
  Write-Step 'moved'
  Invoke-FoundryButton $app 'Recovery'
  Confirm-Dialog $app
  Wait-Until { (Get-Files '*' | Where-Object { $_.DirectoryName -eq $inbox -and $_.Extension -ne '.csv' }).Count -eq $expected.Count } 'the move to be undone'
  Wait-Enabled $app 'Recovery'
  Write-Step 'move-undone'
  Close-App $app

  # 4. Relaunch; nothing left to restore; stay idle so delayed work has time to run.
  $app = Open-App
  Invoke-FoundryButton $app 'Recovery'
  Wait-Enabled $app 'Recovery'
  $numbers = @([regex]::Matches((Get-FoundryValue $app 'Status'), '\d+') | ForEach-Object { [int]$_.Value })
  if ($numbers.Count -lt 1 -or $numbers[0] -ne 0) { throw "Expected nothing left to restore; status: $(Get-FoundryValue $app 'Status')" }
  Start-Sleep -Seconds 10
  Write-Step 'idle-after-recovery'
  Close-App $app
  $app = $null

  Test-Placement
  Start-Sleep -Milliseconds 100
  if ([InvoiceTraffic.Watcher]::Error) { throw "Watcher failed: $([InvoiceTraffic.Watcher]::Error)" }
  $appSockets = @([InvoiceTraffic.Watcher]::Seen() | Where-Object { $_.Pid -ne $PID })
  $unexpected = @($appSockets | Where-Object { -not $_.RemoteAddress -or $_.RemoteAddress -notin $AllowRemote })
  Write-Step 'traffic' @{ appSockets = $appSockets.Count; unexpected = $unexpected.Count; meanPollMs = [Math]::Round([InvoiceTraffic.Watcher]::MeanPollMs, 1) }
  if ($unexpected.Count) { throw "The app opened $($unexpected.Count) unexpected socket(s): $($unexpected -join '; ')" }
  $result = 'passed'
} catch {
  $failure = $_.Exception.Message
  Write-Host "FAILED: $failure"
} finally {
  if ($app -and -not $app.Process.HasExited) { Stop-Process -Id $app.Process.Id -Force }
  [InvoiceTraffic.Watcher]::Stop()
  # The journal is read before the standard account's profile is removed with the account.
  $journal = if ($journalRoots.Count -and $journalName) { Get-Journal } else { $null }
  if ($result -eq 'passed' -and $journal) { Remove-Item -LiteralPath $journal -Recurse -Force -ErrorAction SilentlyContinue }
  if ($registration) {
    # The package leaves the account before the account is removed, while its worker still holds the logon session. A failure
    # here fails the run, because the runner would keep a registration for a removed account.
    try {
      $unregistered = Unregister-FoundryPackageForAccount -Registration $registration -Session $session
      $runAs['removedForAccount'] = $unregistered.Removed
      $runAs['keptForAccount'] = $unregistered.Kept
      if (-not $unregistered.Ok) { throw $unregistered.Error }
    } catch {
      $result = 'failed'
      $cleanupFailure = "removing the package from the account failed: $_"
      Write-Host "FAILED: $cleanupFailure"
    }
  }
  if ($session) {
    try { Stop-FoundryAccountSession -Session $session } catch {
      $result = 'failed'
      $cleanupFailure = "stopping the account's worker failed: $_"
      Write-Host "FAILED: $cleanupFailure"
    }
  }
  if ($account) {
    $removed = Remove-FoundryStandardAccount -Account $account
    $runAs['accountRemoved'] = $removed.accountRemoved
    $runAs['profileRemoved'] = $removed.profileRemoved
  }
  $summary = [ordered]@{
    result = $result; failure = $failure; cleanupFailure = $cleanupFailure; exe = $Exe; appUserModelId = $AppUserModelId; invoices = $Invoices; pdfs = $Pdfs; scans = $Scans; allowRemote = $AllowRemote
    runAs = $runAs
    sleepBetweenPollsMs = 5; polls = [InvoiceTraffic.Watcher]::Polls; meanPollMs = [Math]::Round([InvoiceTraffic.Watcher]::MeanPollMs, 1)
    positiveControl = $control
    sockets = @([InvoiceTraffic.Watcher]::Seen() | Where-Object { $_.Pid -ne $PID } | ForEach-Object { $_.ToString() })
    os = [Environment]::OSVersion.VersionString; arch = $env:PROCESSOR_ARCHITECTURE; ranAt = (Get-Date).ToString('o'); steps = $log
  }
  $summaryName = $(if ($StandardUser) { 'outbound-traffic-standard-user.json' } else { 'outbound-traffic.json' })
  $summary | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 (Join-Path $Out $summaryName)
  if ($result -eq 'passed') {
    if ($sandbox) { Remove-Item -LiteralPath $sandbox -Recurse -Force -ErrorAction SilentlyContinue }
  } else {
    Write-Host "Kept for inspection: $(if ($sandbox) { $sandbox } else { '(no sandbox)' }) and $(if ($journal) { $journal } else { '(no journal)' })"
  }
}
if ($result -ne 'passed') { exit 1 }
