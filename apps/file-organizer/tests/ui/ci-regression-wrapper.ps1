<#
TEMPORARY, for this branch only: ui-capture.yml runs one drive script per job, so this wrapper runs the four UI drives
that cover the confirm form in one job, in order: the confirm form in seven languages at 720 and 683 px, the narrow
window (683 and 500 px), the themes and the keyboard-only core task. It is removed before the PR is merged.

Usage: pwsh -File ci-regression-wrapper.ps1 -Exe <FileOrganizer.App.exe>
#>
param([Parameter(Mandatory)][string]$Exe)
$failed = [Collections.Generic.List[string]]::new()
foreach ($drive in 'long-labels-locales.ps1', 'narrow-window.ps1', 'themes.ps1', 'keyboard-only.ps1') {
  Write-Host "===== $drive"
  $driveArgs = @('-NoProfile', '-File', (Join-Path $PSScriptRoot $drive), '-Exe', $Exe)
  & pwsh @driveArgs
  $code = $LASTEXITCODE
  Write-Host "===== $drive exit code $code"
  if ($code -ne 0) { $failed.Add($drive) }
}
if ($failed.Count) { throw "Drives failed: $($failed -join ', ')" }
Write-Host 'PASS: all four drives'
