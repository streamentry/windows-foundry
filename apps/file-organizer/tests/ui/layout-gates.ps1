<#
Release checklist item 4 (docs/releases/file-organizer.md): the layout gates in one drive. The UI capture workflow runs one
drive per dispatch, so this script runs the gates in order, each in its own folder under -Out, and fails if any fails:
  long-labels-locales.ps1        confirm form at 720 x 720 and 683 x 720, seven languages (both use the compact layout,
                                 because a window of 720 px has less than 700 px of client height)
  long-labels-small-windows.ps1  confirm form at 640 x 720 and 720 x 688, seven languages (compact layout)
  long-labels-locales.ps1        confirm form at 1024 x 800, seven languages (regular layout, client 700 px tall or more),
                                 written to its own folder, long-labels-regular
  narrow-window.ps1              keyboard flow at 683 and 500 px wide, through the command bar or its overflow menu
  layout-rtl-cjk.ps1             confirm form at 720, 683 and 1024 px and the main window, in ar-SA, he-IL, ja-JP, ko-KR,
                                 zh-CN and zh-TW (checklist item 5; right-to-left and CJK layout)
  keyboard-only.ps1              keyboard-only core task (maximized on GitHub Actions)

Usage: pwsh -File layout-gates.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>]
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\layout-gates' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-layout-gates-ui' })
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$gates = @(
  @{ Name = 'long-labels-locales'; Script = 'long-labels-locales.ps1'; Args = @() },
  @{ Name = 'long-labels-small-windows'; Script = 'long-labels-small-windows.ps1'; Args = @() },
  @{ Name = 'long-labels-regular'; Script = 'long-labels-locales.ps1'; Args = @('-Widths', '1024', '-Height', '800') },
  @{ Name = 'narrow-window'; Script = 'narrow-window.ps1'; Args = @() },
  @{ Name = 'layout-rtl-cjk'; Script = 'layout-rtl-cjk.ps1'; Args = @() },
  @{ Name = 'keyboard-only'; Script = 'keyboard-only.ps1'; Args = @() }
)
$failed = [Collections.Generic.List[string]]::new()
foreach ($gate in $gates) {
  Write-Host "== $($gate.Name)"
  & pwsh -NoProfile -File (Join-Path $here $gate.Script) -Exe $Exe -Out (Join-Path $Out $gate.Name) @($gate.Args)
  if ($LASTEXITCODE -ne 0) { $failed.Add($gate.Name) }
}
if ($failed.Count) { throw "Layout gates failed: $($failed -join ', ')" }
Write-Host "PASS: layout gates ($(($gates | ForEach-Object { $_.Name }) -join ', '))"
