<#
Release checklist item 4, 150% scale (docs/releases/file-organizer.md): the confirm form with long localized labels at
150% DPI, in the seven languages of long-labels-locales.ps1.

GitHub's runner shows a 1024 x 768 display, which allows scales up to 125%. This drive switches the display to 1920 x 1080
for the session (the largest mode the runner lists; it allows up to 175%), sets 150%, and runs long-labels-locales.ps1 at
720 x 670 DIPs (1080 x 1005 pixels): the largest window that fits above the taskbar, whose work area is 1008 pixels tall at 150%.
The compact confirm form at 688 DIPs (the 100% gate) does not fit there. A run at 660 DIPs clipped the Total box by 8 DIPs in
four of seven languages (de-DE, el-GR, fr-FR, nl-NL), so the gate uses 670. The app must report 144 dpi. 200% cannot be measured on this runner: no mode it lists is larger than 1920 x 1080, so 200% is not claimed here.
The scale and the mode are restored in finally blocks, even when the gate fails. Summaries are written to
<Out>\150\<language>\720\long-labels.json.

Usage: pwsh -File dpi-scale.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>]
Exit code 0 means the confirm form passed in every language at 150%.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\dpi-scale' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-dpi-scale' })
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $repo 'tools\uitest\FoundryDisplay.psm1') -Force
$Exe = (Resolve-Path $Exe).Path
New-Item -ItemType Directory -Force -Path $Out | Out-Null

$originalScale = Get-FoundryDpiScale
$change = $null
$failure = $null
try {
  $listed = @(Get-FoundryDisplayModes | Where-Object { $_.BitsPerPixel -eq 32 -and $_.Width -eq 1920 -and $_.Height -eq 1080 })
  if (-not $listed.Count) { throw 'The display does not list 1920 x 1080 at 32 bits, so 150% cannot be measured on it.' }
  $change = Set-FoundryDisplayMode -Width 1920 -Height 1080
  Set-FoundryDpiScale -Percent 150 | Out-Null
  & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'long-labels-locales.ps1') -Exe $Exe -Out (Join-Path $Out '150') -Widths 720 -Height 670 -ScalePercent 150
  if ($LASTEXITCODE -ne 0) { throw "The confirm form at 150% failed (exit code $LASTEXITCODE); see the gate output above." }
} catch {
  $failure = $_.Exception.Message
} finally {
  try { Set-FoundryDpiScale -Percent $originalScale.Percent | Out-Null } catch { $failure = "$failure restoring the scale failed: $($_.Exception.Message)" }
  if ($change) { try { Restore-FoundryDisplayMode $change } catch { $failure = "$failure restoring the mode failed: $($_.Exception.Message)" } }
}
if ($failure) { Write-Host "FAIL $failure"; exit 1 }
Write-Host "PASS: confirm form at 150% (720 x 670 DIPs on a 1920 x 1080 display, 144 dpi) in every language of long-labels-locales.ps1"
