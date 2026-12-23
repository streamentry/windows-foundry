# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=dev-proxy -f drive=apps/dev-proxy/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'dev-proxy' -Script {
  param($app, $sample)
  Set-FoundryValue $app Before '{"orders":[{"id":1041,"status":"paid","total":59.90,"customer":{"name":"Ada","country":"DE"}}],"page":1}'
  Set-FoundryValue $app After '{"orders":[{"id":"1042","status":"shipped","total":12.50,"customer":{"name":"Linus"}}],"page":1,"next":2}'
  Invoke-FoundryButton $app Run
  Wait-FoundryText $app Output '\S' | Out-Null; Start-Sleep 1
}
