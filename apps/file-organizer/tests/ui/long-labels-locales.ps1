<#
Release checklist item 4 (docs/releases/file-organizer.md): the confirm form at a 720 px window in each language whose
labels are long. Runs long-labels.ps1 once per language, each into its own folder, and fails if any language fails.

The languages, by total character count of the confirm form's strings (the 31 shipped locales and the qps-ploc
pseudo-locale, 2026-12-22): de-DE is the longest shipped locale; el-GR, fr-FR and nl-NL are next after qps-ploc. hi-IN is included for its
Devanagari text, which needs taller lines and is not among the longest by character count. en-US is the source.
qps-ploc is the QA pseudo-locale: accented, bracketed and padded text, to show clipping a translation could cause.

Usage: pwsh -File long-labels-locales.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>]
Exit code 0 means every language passed; each language's summary is <Out>\<language>\long-labels.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\long-labels' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-long-labels-ui' })
)
$ErrorActionPreference = 'Stop'
$languages = 'en-US', 'de-DE', 'el-GR', 'fr-FR', 'nl-NL', 'hi-IN', 'qps-ploc'
$drive = Join-Path $PSScriptRoot 'long-labels.ps1'
$failed = [Collections.Generic.List[string]]::new()
foreach ($language in $languages) {
  Write-Host "== $language at 720 px"
  & pwsh -NoProfile -File $drive -Exe $Exe -Out (Join-Path $Out $language) -Language $language -Width 720 -Height 720
  if ($LASTEXITCODE -ne 0) { $failed.Add($language) }
}
if ($failed.Count) { throw "Confirm form failed at 720 px in: $($failed -join ', ')" }
Write-Host "PASS: confirm form at 720 px in $($languages -join ', ')"
