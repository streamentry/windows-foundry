<#
Release checklist item 4 (docs/releases/file-organizer.md): the confirm form with long localized labels in windows smaller
than the 720 x 720 and 683 x 720 sizes that long-labels-locales.ps1 already gates.

Runs long-labels.ps1 once per language and size, each into its own folder, and fails if any of them fails. The gated sizes:
  - 640 x 720: a third of a 1920 px screen, one of the snapped widths Windows offers on a large monitor;
  - 720 x 688: a window maximized on a 1366 x 768 laptop (the screen less the taskbar and the title bar).
Both use the compact layout (windows narrower than 660 px or shorter than 720 px, see MainWindow.xaml.cs). The height
decides whether the title and the five fields still fit above the pinned Confirm and Skip buttons, which is what
long-labels.ps1 checks.

Not gated: 720 x 640, a window maximized on a 1280 x 720 screen. Measured on 2026-12-24 (run 51553395266, before the
compact layout) and still short by about 20 px after it, so the fields scroll there; pass -Sizes 720x640 to measure it.

Languages, as in long-labels-locales.ps1: en-US is the source; de-DE, el-GR, fr-FR, nl-NL, hi-IN and qps-ploc are the
ones with the longest labels or the tallest lines.

Usage: pwsh -File long-labels-small-windows.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>] [-Sizes 640x720,720x688]
Exit code 0 means every language passed at every size; each summary is <Out>\<language>\<size>\long-labels.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\long-labels-small' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-long-labels-small-ui' }),
  [ValidatePattern('^\d{3,4}x\d{3,4}$')][string[]]$Sizes = @('640x720', '720x688')
)
$ErrorActionPreference = 'Stop'
$languages = 'en-US', 'de-DE', 'el-GR', 'fr-FR', 'nl-NL', 'hi-IN', 'qps-ploc'
$drive = Join-Path $PSScriptRoot 'long-labels.ps1'
$failed = [Collections.Generic.List[string]]::new()
foreach ($language in $languages) {
  foreach ($size in $Sizes) {
    $parts = $size -split 'x'
    $width = [int]$parts[0]
    $height = [int]$parts[1]
    Write-Host "== $language at $width x $height"
    & pwsh -NoProfile -File $drive -Exe $Exe -Out (Join-Path $Out (Join-Path $language $size)) -Language $language -Width $width -Height $height
    if ($LASTEXITCODE -ne 0) { $failed.Add("$language at $width x $height") }
  }
}
if ($failed.Count) { throw "Confirm form failed in: $($failed -join ', ')" }
Write-Host "PASS: confirm form at $($Sizes -join ', ') in $($languages -join ', ')"
