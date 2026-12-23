# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=local-search -f drive=apps/local-search/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'local-search' -Script {
  param($app, $sample)
  $in = New-Item -ItemType Directory "$sample\Scans"
  New-SampleImage "$in\delivery-note.png" -Width 1240 -Height 1000 -Lines 'Northwind Paper Ltd', 'DELIVERY NOTE', 'Order: PO-77120', 'Reference: INV-2026-1041', '12 boxes of copy paper'
  New-SampleImage "$in\invoice-november.png" -Width 1240 -Height 1000 -Lines 'Northwind Paper Ltd', 'INVOICE', 'Invoice number: INV-2026-1041', 'Date: 14 November 2026', 'Total: EUR 128.40'
  New-SampleImage "$in\receipt.png" -Width 1240 -Height 1000 -Lines 'Blue Harbor Hosting', 'RECEIPT', 'Number: BH-88213', 'Total: EUR 24.00'
  Set-FoundryValue $app Folder $in.FullName; Set-FoundryValue $app Query 'INV-2026-1041'
  Invoke-FoundryButton $app Run; Select-FirstRow $app Results; Start-Sleep 3
}
