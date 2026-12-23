# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=file-organizer -f drive=apps/file-organizer/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'file-organizer' -Script {
  param($app, $sample)
  $in = New-Item -ItemType Directory "$sample\Invoices"
  $rows = @(@('Northwind Paper Ltd', 'billing@northwind-paper.example', 'INV-2026-1041', '14 November 2026', 'EUR 128.40'), @('Blue Harbor Hosting', 'accounts@blueharbor.example', 'BH-88213', '18 November 2026', 'EUR 24.00'), @('Maple Office Supply', 'hello@mapleoffice.example', 'MO-5520', '22 November 2026', 'EUR 310.75'))
  $i = 0; foreach ($r in $rows) { $i++; New-SampleImage "$in\scan-$i.png" -Width 1240 -Height 1754 -Lines $r[0], $r[1], '', 'INVOICE', "Invoice number: $($r[2])", "Invoice date: $($r[3])", '', "Total: $($r[4])" }
  Set-FoundryValue $app Folder $in.FullName
  Invoke-FoundryButton $app Invoices; Start-Sleep 1; Wait-FoundryEnabled $app Invoices -TimeoutMs 90000
  try { Select-FirstRow $app Results -TimeoutMs 5000 } catch { }
  Start-Sleep 2
}
