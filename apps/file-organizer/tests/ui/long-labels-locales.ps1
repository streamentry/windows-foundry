<#
Release checklist item 4 (docs/releases/file-organizer.md): the confirm form in each language whose labels are long, at
720 px (the release gate) and at 683 px (half of a 1366 px laptop screen: a snapped window, the width narrow-window.ps1
uses). Runs long-labels.ps1 once per language and width, each into its own folder, and fails if any of them fails.

The languages, by total character count of the confirm form's strings (the 31 shipped locales and the qps-ploc
pseudo-locale, 2026-12-22): de-DE is the longest shipped locale; el-GR, fr-FR and nl-NL are next after qps-ploc. hi-IN is included for its
Devanagari text, which needs taller lines and is not among the longest by character count. en-US is the source.
qps-ploc is the QA pseudo-locale: accented, bracketed and padded text, to show clipping a translation could cause.

Usage: pwsh -File long-labels-locales.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>] [-Widths 720,683] [-Height 720] [-ScalePercent 100]
-ScalePercent runs every language at that display scale (the caller sets the display; long-labels.ps1 restores the scale it found).
Exit code 0 means every language passed at every width; each summary is <Out>\<language>\<width>\long-labels.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\long-labels' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-long-labels-ui' }),
  [int[]]$Widths = @(720, 683),
  [int]$Height = 720,
  [ValidateRange(100, 300)][int]$ScalePercent = 100
)
$ErrorActionPreference = 'Stop'
$languages = 'en-US', 'de-DE', 'el-GR', 'fr-FR', 'nl-NL', 'hi-IN', 'qps-ploc'
$drive = Join-Path $PSScriptRoot 'long-labels.ps1'
$failed = [Collections.Generic.List[string]]::new()
foreach ($language in $languages) {
  foreach ($width in $Widths) {
    Write-Host "== $language at $width px"
    & pwsh -NoProfile -File $drive -Exe $Exe -Out (Join-Path $Out (Join-Path $language "$width")) -Language $language -Width $width -Height $Height -ScalePercent $ScalePercent
    if ($LASTEXITCODE -ne 0) { $failed.Add("$language at $width x $Height px") }
  }
}
if ($failed.Count) { throw "Confirm form failed in: $($failed -join ', ')" }
Write-Host "PASS: confirm form at $($Widths -join ' and ') px in $($languages -join ', ')"
