<#
Probe for checklist item 4, 150% and 200% scale (docs/releases/file-organizer.md). Not a release gate.

Answers four questions on GitHub's Windows runner, before a gate is written:
  1. Can the signed-in user set the primary display to 150% and 200% (tools/uitest/FoundryDisplay.psm1)?
  2. Does the published app start at that scale and report it (GetDpiForWindow 144 or 192)?
  3. How large is the window, in physical pixels and in DIPs, after it is resized to 720 DIPs wide?
  4. Does the confirm form lay out there: title, fields and pinned buttons on screen?
For each scale it saves the confirm form's PNG and the values it read to dpi-probe.json, then restores the original scale
in a finally block. The app is not changed; no invoice is filed or confirmed.

Usage: pwsh -File dpi-probe.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>]
Exit code 0 means both scales were set, read back and reported by the app; the details are in dpi-probe.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\dpi-probe' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-dpi-probe' })
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $repo 'tools\uitest\FoundryDisplay.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

$failures = [Collections.Generic.List[string]]::new()
$scales = [Collections.Generic.List[object]]::new()
$report = [ordered]@{ screen = [FoundryUi.Display]::Screen(); workArea = [FoundryUi.Display]::WorkArea(); originalPercent = $null; recommendedPercent = $null; scales = $scales; failures = $failures; restoredPercent = $null }

$original = Get-FoundryDpiScale
$report.originalPercent = $original.Percent
$report.recommendedPercent = $original.Recommended

# A sandbox inbox with the same four synthetic invoices as long-labels.ps1; the first file name is 139 characters long.
$sandbox = Join-Path ([IO.Path]::GetTempPath()) ('invoice-dpi-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$inbox = Join-Path $sandbox 'inbox'
New-Item -ItemType Directory -Force -Path $inbox | Out-Null
$inbox = (Get-Item $inbox).FullName
$longName = 'invoice-1-Musterlieferanten-Gesellschaft-mit-beschraenkter-Haftung-LL-2026-1-Rechnung-vom-2026-11-01-Zahlungsziel-30-Tage-Scan-final-v2.txt'
$names = @($longName) + (2..4 | ForEach-Object { "invoice-$_.txt" })
foreach ($i in 1..4) {
  [IO.File]::WriteAllText((Join-Path $inbox $names[$i - 1]), "Supplier: Langwierige Musterlieferanten Gesellschaft mit beschränkter Haftung $i`nInvoice ID: LL-2026-$i`nDate: 2026-11-0$i`nCurrency: EUR`nTotal: 1234.56`n")
}

try {
  foreach ($percent in 150, 200) {
    $row = [ordered]@{ percent = $percent; expectedDpi = [int](96 * $percent / 100) }
    $scales.Add($row)
    $app = $null
    try {
      $row.previousPercent = Set-FoundryDpiScale -Percent $percent
      $row.readBackPercent = (Get-FoundryDpiScale).Percent
      $app = Start-FoundryApp -Exe $Exe -Environment @{ FOUNDRY_UI_LANGUAGE = 'de-DE' }
      Assert-FoundryForeground $app
      $app.Window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([Windows.Automation.WindowVisualState]::Normal)
      Start-Sleep -Milliseconds 800
      $start = $app.Window.Current.BoundingRectangle
      $row.startPhysical = "$([math]::Round($start.Width))x$([math]::Round($start.Height))"
      $physical = [int](720 * $percent / 100)
      try {
        $app.Window.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern).Resize($physical, $physical)
      } catch {
        $row.resizeError = $_.Exception.Message
      }
      Start-Sleep -Milliseconds 800
      Set-FoundryValue $app 'Folder' $inbox
      Invoke-FoundryButton $app 'Invoices'
      [void](Find-FoundryElement $app 'ConfirmButton' -TimeoutMs 30000)
      [void](Wait-FoundryText $app 'ConfirmTitle' '\S')
      Start-Sleep -Seconds 1
      $shot = Save-FoundryWindowImage $app (Join-Path $Out "confirm-$percent.png")
      $win = $app.Window.Current.BoundingRectangle
      $row.appDpi = $shot.Dpi
      $row.windowPhysical = "$([math]::Round($win.Width))x$([math]::Round($win.Height))"
      $row.windowDip = "$([math]::Round($win.Width * 96 / $shot.Dpi))x$([math]::Round($win.Height * 96 / $shot.Dpi))"
      $row.controls = [ordered]@{}
      foreach ($id in 'ConfirmScroll', 'ConfirmTitle', 'TotalBox', 'ConfirmButton', 'SkipButton') {
        $r = (Find-FoundryElement $app $id).Current.BoundingRectangle
        $row.controls[$id] = if ($r.IsEmpty) { 'no bounds' } else { '{0},{1},{2},{3}' -f [math]::Round($r.Left), [math]::Round($r.Top), [math]::Round($r.Right), [math]::Round($r.Bottom) }
      }
      $row.unnamedControls = @(Get-FoundryAccessibilityIssues $app).Count
      if ($row.appDpi -ne $row.expectedDpi) { $failures.Add("${percent}%: the app reports $($row.appDpi) dpi, not $($row.expectedDpi)") }
    } catch {
      $failures.Add("${percent}%: $($_.Exception.Message)")
    } finally {
      if ($app) { Stop-FoundryApp $app }
    }
  }
} finally {
  try { Set-FoundryDpiScale -Percent $original.Percent | Out-Null } catch { $failures.Add("restore: $($_.Exception.Message)") }
  try { $report.restoredPercent = (Get-FoundryDpiScale).Percent } catch { $report.restoredPercent = "unknown: $($_.Exception.Message)" }
  Remove-Item -Recurse -Force $sandbox -ErrorAction SilentlyContinue
  $report | ConvertTo-Json -Depth 6 | Set-Content -Path (Join-Path $Out 'dpi-probe.json') -Encoding utf8
}

if ($failures.Count) { $failures | ForEach-Object { Write-Host "FAIL $_" }; exit 1 }
Write-Host "PASS: the display reached 150% and 200%, and the app reported 144 and 192 dpi (restored to $($report.restoredPercent)%)"
