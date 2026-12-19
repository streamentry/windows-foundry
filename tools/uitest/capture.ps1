<#
Launches a published app in light and dark theme, saves window screenshots, measures time to first
window and lists controls a screen reader cannot name. Optionally runs the app's own drive script.
Writes <Out>/report.json and <Out>/summary.md. Used by .github/workflows/ui-capture.yml so agents
working on macOS or Linux can see and check the real Windows UI.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [Parameter(Mandatory)][string]$Out,
  [string]$Drive,
  [string[]]$DriveArgs = @(),
  [switch]$FailOnAccessibility
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'FoundryUi.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null

$report = [ordered]@{ exe = $Exe; captured = (Get-Date).ToString('o'); os = [Environment]::OSVersion.VersionString; themes = @(); accessibility = @(); drive = $null }
$previous = $null
$themeChanged = $false
try {
  foreach ($theme in 'Light', 'Dark') {
    $before = Set-FoundryAppTheme $theme
    if (-not $themeChanged) { $previous = $before; $themeChanged = $true }
    $app = Start-FoundryApp -Exe $Exe
    try {
      Start-Sleep -Seconds 2
      $shot = Save-FoundryWindowImage $app (Join-Path $Out "$($theme.ToLower()).png")
      $report.themes += [ordered]@{ theme = $theme; startupMs = $app.StartupMs; image = (Split-Path $shot.Path -Leaf); width = $shot.Width; height = $shot.Height; dpi = $shot.Dpi; title = $app.Window.Current.Name }
      if ($theme -eq 'Light') { $report.accessibility = @(Get-FoundryAccessibilityIssues $app) }
    } finally { Stop-FoundryApp $app }
  }
} finally { if ($themeChanged) { Restore-FoundryAppTheme $previous } }

if ($Drive) {
  $log = Join-Path $Out 'drive.log'
  $clock = [Diagnostics.Stopwatch]::StartNew()
  & pwsh -NoProfile -File $Drive -Exe $Exe @DriveArgs *>&1 | Tee-Object -FilePath $log
  $report.drive = [ordered]@{ script = $Drive; exitCode = $LASTEXITCODE; seconds = [math]::Round($clock.Elapsed.TotalSeconds, 1); log = 'drive.log' }
}

$report | ConvertTo-Json -Depth 6 | Set-Content -Path (Join-Path $Out 'report.json') -Encoding utf8
$lines = @("# UI capture", '', "- Executable: ``$Exe``", "- OS: $($report.os)")
foreach ($t in $report.themes) { $lines += "- $($t.theme): first window in $($t.startupMs) ms, $($t.width)x$($t.height) at $($t.dpi) dpi, ``$($t.image)``" }
$lines += "- Controls without an accessible name: $(@($report.accessibility).Count)"
foreach ($a in $report.accessibility) { $lines += "  - $($a.Type) ``$($a.AutomationId)``" }
if ($report.drive) { $lines += "- Drive script ``$($report.drive.script)``: exit $($report.drive.exitCode) in $($report.drive.seconds) s" }
$lines -join "`n" | Set-Content -Path (Join-Path $Out 'summary.md') -Encoding utf8
Get-Content (Join-Path $Out 'summary.md')

if ($report.drive -and $report.drive.exitCode -ne 0) { throw "Drive script failed with exit code $($report.drive.exitCode)" }
if ($FailOnAccessibility -and @($report.accessibility).Count) { throw "$(@($report.accessibility).Count) control(s) have no accessible name" }
