# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=deskbar -f drive=apps/deskbar/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'deskbar' -Script {
  param($app, $sample)
  Start-Sleep 8
}
