# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=context-menu-manager -f drive=apps/context-menu-manager/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'context-menu-manager' -Script {
  param($app, $sample)
  Invoke-FoundryButton $app Refresh
  Wait-FoundryText $app Output '\S' -TimeoutMs 60000 | Out-Null; Start-Sleep 1
}
