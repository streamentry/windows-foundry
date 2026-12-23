# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=macro-recorder -f drive=apps/macro-recorder/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'macro-recorder' -Script {
  param($app, $sample)
  Set-Content "$sample\Monthly checklist.txt" 'Open the monthly export and check the totals.'
  $n = Start-Process notepad.exe "$sample\Monthly checklist.txt" -PassThru; Start-Sleep 3
  try {
    foreach ($t in 'Check the totals in the monthly export', 'Save a copy for the bookkeeper') {
      Invoke-FoundryButton $app Capture
      $n.Refresh(); [void][FoundryUi.Native]::SetForegroundWindow($n.MainWindowHandle); Start-Sleep 5
      Set-FoundryValue $app Instruction $t; Invoke-FoundryButton $app Add; Start-Sleep 1
    }
  } finally { Stop-Process -Id $n.Id -ErrorAction SilentlyContinue }
}
