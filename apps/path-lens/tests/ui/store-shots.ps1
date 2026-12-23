# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=path-lens -f drive=apps/path-lens/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'path-lens' -Script {
  param($app, $sample)
  Set-FoundryValue $app WorkingFolder $sample; Set-FoundryValue $app Command 'python'
  Invoke-FoundryButton $app Diagnose
  Wait-FoundryText $app CommandReport '\S' | Out-Null; Start-Sleep 1
}
