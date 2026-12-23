# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=local-dictation -f drive=apps/local-dictation/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'local-dictation' -Script {
  param($app, $sample)
  Set-FoundryValue $app GlossaryBox "kubectl = cube control`nNguyễn Văn An = Nguyen Van An`nSentry = sentry"
  Set-FoundryValue $app Output 'Ask Nguyen Van An to run cube control again, then check the error in sentry.'
  Invoke-FoundryButton $app CheckTerms; Start-Sleep 2
}
