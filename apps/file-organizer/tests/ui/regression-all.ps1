# Temporary for this run only: runs the three regression drives in one CI job, so that the build passes all of them.
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
$failed = [Collections.Generic.List[string]]::new()
foreach ($drive in 'themes.ps1', 'keyboard-only.ps1', 'narrow-window.ps1') {
  Write-Host "== $drive"
  & pwsh -NoProfile -File (Join-Path $PSScriptRoot $drive) -Exe $Exe
  if ($LASTEXITCODE -ne 0) { $failed.Add($drive) }
}
if ($failed.Count) { throw "Regression drives failed: $($failed -join ', ')" }
Write-Host 'PASS: themes, keyboard-only and narrow-window'
