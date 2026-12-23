# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=duplicate-finder -f drive=apps/duplicate-finder/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'duplicate-finder' -Script {
  param($app, $sample)
  $in = New-Item -ItemType Directory "$sample\Phone import"; $ar = New-Item -ItemType Directory "$sample\Photos\2026"
  $i = 0; foreach ($c in '#875600', '#00628A', '#96307F', '#276747', '#6A3FA3', '#43607A') { $i++; New-SampleImage "$in\IMG_000$i.jpg" -Color $c -Width (1600 + 40 * $i) }
  Copy-Item "$in\IMG_0001.jpg", "$in\IMG_0002.jpg", "$in\IMG_0003.jpg" $ar
  Set-FoundryValue $app Incoming $in.FullName; Set-FoundryValue $app Archive "$sample\Photos"
  Invoke-FoundryButton $app Run; Start-Sleep 1; Wait-FoundryEnabled $app Run; Start-Sleep 2
}
