<#
Probe for checklist item 4, 150% and 200% scale (docs/releases/file-organizer.md). Not a release gate.

The first probe found that the runner's display allows only 100% and 125% (its width is about 1024 px, and Windows does
not offer a scale that makes the effective width smaller than 800 px). This probe:
  1. lists the display modes and, when the runner has one, switches the display to 2560 x 1440 or 1920 x 1080 for this
     session only (nothing is written to the registry);
  2. sets 150% and 200% (tools/uitest/FoundryDisplay.psm1), launches the published app in German and fits its window to
     the confirm form's gate size (720 x 688 DIPs) where the work area allows;
  3. records the DPI the app reports, the window's size in physical pixels and DIPs and the confirm form's controls,
     and saves one PNG per scale.
It changes no invoice and no app setting. The scale and the mode are restored in finally blocks, and dpi-probe.json holds
every value read. Exit code 0 means both scales were set, read back and reported by the app.

Usage: pwsh -File dpi-probe.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>]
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
$startMode = [FoundryUi.Display]::ModeOf([FoundryUi.Display]::SaveCurrentMode())
$report = [ordered]@{
  startMode = "$($startMode[0])x$($startMode[1])"
  modesAt32Bits = @(Get-FoundryDisplayModes | Where-Object { $_.BitsPerPixel -eq 32 } | ForEach-Object { "$($_.Width)x$($_.Height)" } | Select-Object -Unique)
  modeChosen = $null; modeTest = $null; modeError = $null; modeChanged = $false
  screenAfterMode = $null; workAreaAfterMode = $null; scaleAfterMode = $null
  originalPercent = $null; recommendedPercent = $null
  scales = $scales; failures = $failures; restoredPercent = $null; restoredMode = $null
}

$originalScale = Get-FoundryDpiScale
$report.originalPercent = $originalScale.Percent
$report.recommendedPercent = $originalScale.Recommended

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

$change = $null
try {
  $choice = @('2560x1440', '1920x1080') | Where-Object { $report.modesAt32Bits -contains $_ } | Select-Object -First 1
  $report.modeChosen = $choice
  if ($choice) {
    try {
      $parts = $choice.Split('x')
      $width = [int]$parts[0]; $height = [int]$parts[1]
      $report.modeTest = [FoundryUi.Display]::ChangeMode($width, $height, $true)
      if ($report.modeTest -eq 0) { $change = Set-FoundryDisplayMode -Width $width -Height $height; $report.modeChanged = $true }
    } catch {
      $report.modeError = $_.Exception.Message
    }
  }
  $report.screenAfterMode = [FoundryUi.Display]::Screen() -join 'x'
  $report.workAreaAfterMode = [FoundryUi.Display]::WorkArea() -join ','
  $range = Get-FoundryDpiScale
  $report.scaleAfterMode = [ordered]@{ percent = $range.Percent; recommended = $range.Recommended; minRel = $range.MinRel; maxRel = $range.MaxRel }

  foreach ($percent in 150, 200) {
    $row = [ordered]@{ percent = $percent; expectedDpi = [int](96 * $percent / 100) }
    $scales.Add($row)
    $app = $null
    try {
      $row.previousPercent = Set-FoundryDpiScale -Percent $percent
      $row.readBackPercent = (Get-FoundryDpiScale).Percent
      $work = [FoundryUi.Display]::WorkArea()
      $row.workArea = $work -join ','
      $physW = [math]::Min([int](720 * $percent / 100), ($work[2] - $work[0]) - 16)
      $physH = [math]::Min([int](688 * $percent / 100), ($work[3] - $work[1]) - 48)
      $row.requestedPhysical = "${physW}x${physH}"
      $app = Start-FoundryApp -Exe $Exe -Environment @{ FOUNDRY_UI_LANGUAGE = 'de-DE' }
      Assert-FoundryForeground $app
      $app.Window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([Windows.Automation.WindowVisualState]::Normal)
      Start-Sleep -Milliseconds 800
      $transform = $app.Window.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern)
      try {
        $transform.Move($work[0], $work[1])
        $transform.Resize($physW, $physH)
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
      $row.windowAt = "$([math]::Round($win.Left)),$([math]::Round($win.Top))"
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
  try { Set-FoundryDpiScale -Percent $originalScale.Percent | Out-Null } catch { $failures.Add("restore scale: $($_.Exception.Message)") }
  if ($change) { try { Restore-FoundryDisplayMode $change } catch { $failures.Add("restore mode: $($_.Exception.Message)") } }
  try { $report.restoredPercent = (Get-FoundryDpiScale).Percent } catch { $report.restoredPercent = "unknown" }
  $endMode = [FoundryUi.Display]::ModeOf([FoundryUi.Display]::SaveCurrentMode())
  $report.restoredMode = "$($endMode[0])x$($endMode[1])"
  Remove-Item -Recurse -Force $sandbox -ErrorAction SilentlyContinue
  $report | ConvertTo-Json -Depth 6 | Set-Content -Path (Join-Path $Out 'dpi-probe.json') -Encoding utf8
}

if ($failures.Count) { $failures | ForEach-Object { Write-Host "FAIL $_" }; exit 1 }
Write-Host "PASS: the display reached 150% and 200%, and the app reported 144 and 192 dpi (scale restored to $($report.restoredPercent)%, mode to $($report.restoredMode))"
