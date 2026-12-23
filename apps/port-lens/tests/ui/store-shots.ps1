# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=port-lens -f drive=apps/port-lens/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'port-lens' -Script {
  param($app, $sample)
  $l = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 3000); $l.Start()
  try {
    Invoke-FoundryButton $app Refresh; Wait-FoundryEnabled $app Diagnose; Set-FoundryValue $app Filter '3000'
    Invoke-FoundryButton $app Diagnose; Wait-FoundryText $app Report '\S' | Out-Null; Start-Sleep 1
  } finally { $l.Stop() }
}
