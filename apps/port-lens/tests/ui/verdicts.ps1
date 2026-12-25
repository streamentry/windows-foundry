# Checks the running app against two real port conflicts that version 1.0.0 explained wrongly (PRODUCT.md, "Port error 10013"),
# and against two ordinary ones. Needs an administrator, because it adds a port exclusion and listens through HTTP.sys;
# it removes both. Throwaway machine only.
#   gh workflow run msix-package.yml --ref <branch> -f slug=port-lens -f version=X.Y.Z -f flavor=test -f drive=apps/port-lens/tests/ui/verdicts.ps1
param([Parameter(Mandatory)][string]$Exe, [string]$AppUserModelId = '', [string]$Out = '')
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\FoundryUi.psm1') -Force
$excluded = 38080; $http = 38500; $busy = 38400; $free = 38600
$failed = [Collections.Generic.List[string]]::new()

function Test-Bind([string]$Address, [int]$Port) {
  $s = [Net.Sockets.Socket]::new('InterNetwork', 'Stream', 'Tcp')
  try { $s.Bind([Net.IPEndPoint]::new([Net.IPAddress]::Parse($Address), $Port)); 0 }
  catch { $_.Exception.GetBaseException().ErrorCode }
  finally { $s.Dispose() }
}
function Test-Verdict([string]$Name, [string]$Address, [int]$Port, [int]$WindowsSays, [string]$Verdict, [string[]]$Has = @(), [string[]]$HasNot = @()) {
  $real = Test-Bind $Address $Port
  Set-FoundryValue $app Target $Address; Set-FoundryValue $app Port "$Port"
  Invoke-FoundryButton $app Diagnose
  $text = Wait-FoundryText $app Report "port $Port\b"
  $problems = @()
  if ($real -ne $WindowsSays) { $problems += "Windows answered $real, expected $WindowsSays" }
  if ($text -notmatch "Verdict: $Verdict ") { $problems += "verdict is not $Verdict" }
  foreach ($x in $Has) { if ($text -notlike "*$x*") { $problems += "'$x' is missing" } }
  foreach ($x in $HasNot) { if ($text -like "*$x*") { $problems += "'$x' is present" } }
  if ($Out) { Save-FoundryWindowImage $app (Join-Path $Out "$Name.png") }
  if ($problems) { $failed.Add($Name); "FAIL  ${Name}: $($problems -join '; ')`n$text" } else { "PASS  ${Name}: Windows $real, $Verdict" }
}

if ($Out) { New-Item -ItemType Directory $Out -Force | Out-Null }
$app = $null; $listener = $null; $holder = $null; $added = $false
try {
  netsh interface ipv4 add excludedportrange protocol=tcp startport=$excluded numberofports=1 store=active | Out-Null
  if ($LASTEXITCODE -ne 0) { throw 'Could not add the port exclusion. Run as administrator.' }
  $added = $true
  $listener = [Net.HttpListener]::new(); $listener.Prefixes.Add("http://+:$http/"); $listener.Start()
  $holder = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $busy); $holder.Start()
  $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  Maximize-FoundryWindow $app
  Invoke-FoundryButton $app Refresh; Wait-FoundryEnabled $app Diagnose
  Test-Verdict 'administered-exclusion' '127.0.0.1' $excluded 0 'NoConflictObserved' @('administered exclusion') @('10013 (WSAEACCES')
  Test-Verdict 'http-sys' '0.0.0.0' $http 10013 'InUse' @('10013 (WSAEACCES', 'PID 4') @('10048')
  Test-Verdict 'ordinary-listener' '127.0.0.1' $busy 10048 'InUse' @('10048 (WSAEADDRINUSE)', "PID $PID") @('10013 (WSAEACCES')
  Test-Verdict 'free-port' '127.0.0.1' $free 0 'NoConflictObserved' @() @('administered')
} finally {
  if ($app) { Stop-FoundryApp $app }
  if ($holder) { $holder.Stop() }
  if ($listener) { $listener.Stop() }
  if ($added) { netsh interface ipv4 delete excludedportrange protocol=tcp startport=$excluded numberofports=1 store=active | Out-Null }
}
if ($failed.Count) { "Failed: $($failed -join ', ')"; exit 1 }
exit 0
