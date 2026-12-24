<#
Release checklist item 4 (docs/releases/file-organizer.md): the layout gates in one drive. The UI capture workflow runs one
drive per dispatch, so this script runs the gates in order, each in its own folder under -Out, and fails if any fails:
  long-labels-locales.ps1        confirm form at 720 x 720 and 683 x 720 (regular layout), seven languages
  long-labels-small-windows.ps1  confirm form at 640 x 720 and 720 x 688 (compact layout), seven languages
  narrow-window.ps1              keyboard flow at 683 and 500 px wide, through the command bar or its overflow menu
  keyboard-only.ps1              keyboard-only core task (maximized on GitHub Actions)

Usage: pwsh -File layout-gates.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>]
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\layout-gates' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-layout-gates-ui' })
)
$ErrorActionPreference = 'Stop'
$gates = 'long-labels-locales.ps1', 'long-labels-small-windows.ps1', 'narrow-window.ps1', 'keyboard-only.ps1'
$failed = [Collections.Generic.List[string]]::new()
foreach ($gate in $gates) {
  Write-Host "== $gate"
  $name = [IO.Path]::GetFileNameWithoutExtension($gate)
  & pwsh -NoProfile -File (Join-Path $PSScriptRoot $gate) -Exe $Exe -Out (Join-Path $Out $name)
  if ($LASTEXITCODE -ne 0) { $failed.Add($gate) }
}
if ($failed.Count) { throw "Layout gates failed: $($failed -join ', ')" }
Write-Host "PASS: layout gates ($($gates -join ', '))"
