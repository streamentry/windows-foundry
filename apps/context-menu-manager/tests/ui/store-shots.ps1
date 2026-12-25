# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=context-menu-manager -f drive=apps/context-menu-manager/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'context-menu-manager' -Script {
  param($app, $sample)
  Set-FoundryValue $app FileToTime 'C:\Windows\win.ini'
  Invoke-FoundryButton $app TimeMenu
  Wait-FoundryText $app Status 'No setting was changed' -TimeoutMs 120000 | Out-Null; Start-Sleep 1
}
