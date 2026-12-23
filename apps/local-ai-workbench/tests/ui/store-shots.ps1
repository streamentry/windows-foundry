# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=local-ai-workbench -f drive=apps/local-ai-workbench/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'local-ai-workbench' -Script {
  param($app, $sample)
  Set-FoundryValue $app Before "1. Payment`nThe client shall pay each invoice within 30 days.`n`n2. Notice`nEither party may end this agreement with 60 days written notice.`n`n3. Liability`nThe supplier is liable for direct damage up to 10,000 EUR."
  Set-FoundryValue $app After "1. Notice`nEither party may end this agreement with 30 days written notice.`n`n2. Payment`nThe client shall pay each invoice within 30 days.`n`n3. Liability`nThe supplier is not liable for direct damage up to 10,000 EUR."
  Invoke-FoundryButton $app Run
  Wait-FoundryText $app Output '\S' | Out-Null; Start-Sleep 1
}
