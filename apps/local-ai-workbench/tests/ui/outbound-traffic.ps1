<#
Store listing claim check (apps/local-ai-workbench/store/listing.json: "The text you compare is never uploaded."; the window's
own line: "Your documents stay on this PC."). This drive checks the claim for the app's own process, with a build that has no
telemetry values, which must be silent: it opens no socket at all.

Drives the published exe (-Exe, as tools/uitest/capture.ps1 passes it) through UI Automation and records every TCP connection
and UDP endpoint that the app's process owns, from its launch until it has closed. The watcher is tools/uitest/FoundryNetwork.psm1
(Windows IP Helper tables; no admin rights).

Flow, every step through the app's window:
  1. Launch and maximize. Paste a previous and a new version of a three-clause agreement. The new version adds the marker
     TRAFFIC-MARKER and changes the governing law. Choose Compare clauses and wait for the report.
  2. Stay idle for 5 seconds, then close the window.

Checks (exit 0 only if all of them pass):
  - Positive control: this script opens a loopback TCP connection and holds it for 200 ms. The watcher must record it under this
    script's own process id. Without it the run fails instead of reporting "no traffic".
  - The report has at least one material change and names the new words Freedonia and Ruritania.
  - The app owns no socket. With -AllowRemote, only sockets whose remote address is listed are accepted. The release-candidate
    drive (outbound-release-candidate.ps1) passes 127.0.0.1 and checks its own test port.

Limits (state them with any result): a connection that opens and closes within one 5 ms poll can be missed; a connection is
attributed only to a watched process, and this script watches the app from the moment it starts it; DNS lookups run in the
Windows DNS Client service, not in the app; child processes are not watched; this does not block the network.

Writes <Out>\outbound-traffic.json (default: a folder under %TEMP%) and prints the same facts to the log. Exit code 0 means
every check passed.
Usage: powershell -File outbound-traffic.ps1 -Exe <LocalAiWorkbench.App.exe> [-AllowRemote 127.0.0.1] [-Out <folder>]
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string[]]$AllowRemote = @(),
  [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'document-change-traffic')
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $repo 'tools\uitest\FoundryNetwork.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

$previous = @'
1. Services. The Provider shall deliver the Services described in Schedule A.
2. Fees. The Client shall pay each invoice within 30 days.
3. Governing law. This agreement is governed by the laws of Ruritania.
'@
$revised = @'
1. Services. The Provider may deliver the Services described in Schedule A. TRAFFIC-MARKER
2. Fees. The Client shall pay each invoice within 30 days.
3. Governing law. This agreement is governed by the laws of Freedonia.
'@

$problems = New-Object System.Collections.Generic.List[string]
$summary = [ordered]@{ exe = $Exe; allowRemote = @($AllowRemote) }

# Positive control: a loopback connection owned by this script must be seen by the watcher.
Start-FoundrySocketWatch -IntervalMs 5
Watch-FoundryProcess -Id $PID
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
$controlPort = ([Net.IPEndPoint]$listener.LocalEndpoint).Port
$controlClient = [Net.Sockets.TcpClient]::new()
$controlClient.Connect([Net.IPAddress]::Loopback, $controlPort)
$controlPeer = $listener.AcceptTcpClient()
Start-Sleep -Milliseconds 200
$control = @(Get-FoundrySockets -ProcessId $PID | Where-Object { $_.Protocol -eq 'TCP' -and $_.Remote -eq "127.0.0.1:$controlPort" })
$controlPeer.Close()
$controlClient.Close()
$listener.Stop()
$summary['positiveControl'] = ($control.Count -gt 0)
if ($control.Count -eq 0) { throw 'The positive control was not seen: the socket watcher cannot be trusted for this run.' }

# The app: launched by this script, so the watcher has its process id from the first moment.
$process = Start-Process -FilePath $Exe -PassThru
Watch-FoundryProcess -Id $process.Id
$window = $null
$clock = [Diagnostics.Stopwatch]::StartNew()
while (-not $window -and $clock.Elapsed.TotalSeconds -lt 30) {
  if ($process.HasExited) { throw "The app exited during startup with code $($process.ExitCode)." }
  Start-Sleep -Milliseconds 100
  $window = [Windows.Automation.AutomationElement]::RootElement.FindFirst(
    [Windows.Automation.TreeScope]::Children,
    [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty, $process.Id))
}
if (-not $window) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue; throw 'No window within 30 seconds.' }
$app = [pscustomobject]@{ Process = $process; Window = $window }

try {
  Maximize-FoundryWindow -App $app
  Set-FoundryValue -App $app -Id 'Before' -Value $previous
  Set-FoundryValue -App $app -Id 'After' -Value $revised
  Invoke-FoundryButton -App $app -Id 'Run'
  $report = Wait-FoundryText -App $app -Id 'Output' -Pattern '^Material changes: \d+\.'
  $material = [int]([regex]::Match($report, '^Material changes: (\d+)\.').Groups[1].Value)
  $namesNewWords = ($report -match 'Freedonia') -and ($report -match 'Ruritania')
  $summary['materialChanges'] = $material
  $summary['reportNamesNewWords'] = $namesNewWords
  if ($material -lt 1 -or -not $namesNewWords) { $problems.Add('the comparison did not report the changes') }
  Start-Sleep -Seconds 5
  Close-FoundryApp -App $app
} finally {
  Stop-FoundryApp -App $app
}

Stop-FoundrySocketWatch
$summary['watcher'] = Get-FoundryWatchStats
Write-Host "Watcher: $($summary['watcher'].Polls) polls, mean poll interval $($summary['watcher'].MeanPollMs) ms."
$appSockets = @(Get-FoundrySockets -ProcessId $process.Id)
$unexpected = @($appSockets | Where-Object { -not ($AllowRemote.Count -gt 0 -and $_.RemoteAddress -and ($_.RemoteAddress -in $AllowRemote)) })
$summary['appSocketCount'] = $appSockets.Count
$summary['appSockets'] = @($appSockets | ForEach-Object { $_.ToString() })
$summary['unexpectedAppSocketCount'] = $unexpected.Count
if ($unexpected.Count -gt 0) { $problems.Add("$($unexpected.Count) socket(s) of the app were not expected") }
$result = if ($problems.Count -eq 0) { 'passed' } else { 'failed' }
$summary['result'] = $result
$summary['problems'] = @($problems)
$summary | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $Out 'outbound-traffic.json') -Encoding utf8
Write-Host "Document Change Evidence outbound check: $result. Positive control seen: $($summary['positiveControl']). Material changes: $material. App sockets: $($appSockets.Count) (unexpected $($unexpected.Count))."
foreach ($socket in $appSockets) { Write-Host "  app socket: $($socket.ToString())" }
foreach ($problem in $problems) { Write-Host "  problem: $problem" }
if ($result -ne 'passed') { exit 1 }
