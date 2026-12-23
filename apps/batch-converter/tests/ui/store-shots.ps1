# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=batch-converter -f drive=apps/batch-converter/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'batch-converter' -Script {
  param($app, $sample)
  $in = New-Item -ItemType Directory "$sample\Product photos"; $to = New-Item -ItemType Directory "$sample\For marketplace"
  $i = 0; foreach ($c in '#875600', '#00628A', '#96307F', '#276747', '#6A3FA3') { $i++; New-SampleImage "$in\product-$i.jpg" -Color $c -Width 2400 -Height 1800 }
  Set-FoundryValue $app Source $in.FullName; Set-FoundryValue $app Destination $to.FullName
  Invoke-FoundryButton $app Run
  Wait-FoundryText $app Output 'product-5' -TimeoutMs 60000 | Out-Null; Start-Sleep 1
}
