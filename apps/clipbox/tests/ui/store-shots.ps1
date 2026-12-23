# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=clipbox -f drive=apps/clipbox/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'clipbox' -Script {
  param($app, $sample)
  $items = [ordered]@{ 'Shipping reply' = 'Your order left our warehouse today. You will get a tracking link by email.'; 'Meeting link note' = 'Weekly review, Tuesday 10:00, room 4.'; 'Build command' = 'dotnet test -c Release' }
  foreach ($n in $items.Keys) { Set-FoundryValue $app SnippetName $n; Set-FoundryValue $app Body $items[$n]; Invoke-NamedButton $app 'Add snippet'; Start-Sleep -Milliseconds 500 }
  Select-FirstRow $app Rows; Start-Sleep 1
}
