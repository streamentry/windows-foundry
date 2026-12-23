# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=focus-blocker -f drive=apps/focus-blocker/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'focus-blocker' -Script {
  param($app, $sample)
  Set-FoundryValue $app Intention 'Finish the first draft of the November report'
  Set-FoundryValue $app CheckApps 'msedge, discord'
  Invoke-FoundryButton $app Start; Start-Sleep 3
}
