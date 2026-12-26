<#
Release checklist item 4 (docs/releases/file-organizer.md): the confirm form with long localized labels at a 720 px window.

Launches the published Invoice Inbox exe in one display language (FOUNDRY_UI_LANGUAGE, a QA-only override read in
App.xaml.cs, default de-DE: its labels are among the longest of the shipped locales), resized to -Width x -Height
(default 720 x 720, the narrowest width the release gate names for the confirm form), with four invoices read so the
confirm form is open. The first invoice's file name is 139 characters long, and the form's title is that file name.
With real UI Automation geometry (no key presses, no typing) it checks that:
  - the title is one line, inside the form column (a long file name is trimmed with an ellipsis, so it cannot push the
    fields down), and its accessible name is the full file name;
  - the form's title and all five fields (SupplierBox, IdBox, DateBox, CurrencyBox, TotalBox) are on screen, fully
    inside the scrolling field panel (ConfirmScroll), so a value to confirm is never hidden by layout;
  - Confirm and Skip are pinned below that panel (their top edge is at or below the panel's bottom edge), on screen,
    inside the window, and do not overlap each other, so a pinned button never covers a field or another button;
  - the results list beside the form is at least 150 px wide, so the form's minimum width never squeezes the list;
  - every interactive control in the window has an accessible name.
UI Automation reports a control that is cut off with only its visible part, so the drive also compares each field's
height with the tallest one, and checks that Confirm and Skip end well inside the form column. It then reads the
window's PNG pixels, mapped from the window's visible frame: the pinned row must not show ink at the form's right edge.
A window PNG is saved for review; whether a label wraps or fits inside its button is still judged from that PNG by eye.
It does not change any Windows setting, so it runs on any desktop of the GitHub runner or a local session.
In a right-to-left language (ar, he, fa, ur) the form's start edge is its right edge: the pinned row and the title start
there, so the edge checks and the pixel band are mirrored to the left edge. Left-to-right languages are checked as before.

Usage: pwsh -File long-labels.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>] [-Language de-DE] [-Width 720] [-Height 720] [-ScalePercent 100]
-Width and -Height are DIPs. -ScalePercent (checklist 4, 150%) sets the display's DPI scale for the run and restores it; the
window is resized to the same DIPs in physical pixels, and every pixel threshold scales with it. The display must allow the scale.
Exit code 0 means every check passed; the summary is written to <Out>\long-labels.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\long-labels' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-long-labels-ui' }),
  [ValidatePattern('^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$')][string]$Language = 'de-DE',
  [int]$Width = 720,
  [int]$Height = 720,
  [ValidateRange(100, 300)][int]$ScalePercent = 100
)
$ErrorActionPreference = 'Stop'
$rtl = $Language -match '^(ar|he|fa|ur)(-|$)'   # right-to-left: the form's start edge is its right edge
$f = $ScalePercent / 100.0   # DIPs to physical pixels: every pixel threshold and margin below is its 100% value times $f
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $repo 'tools\uitest\FoundryDisplay.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

$sandbox = Join-Path ([IO.Path]::GetTempPath()) ('invoice-labels-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$inbox = Join-Path $sandbox 'inbox'
New-Item -ItemType Directory -Force -Path $inbox | Out-Null
$inbox = (Get-Item $inbox).FullName
# The first name sorts first, so its invoice is the one the form opens on. Synthetic, 139 characters: long enough that a
# wrapped title would take five lines at 720 px.
$longName = 'invoice-1-Musterlieferanten-Gesellschaft-mit-beschraenkter-Haftung-LL-2026-1-Rechnung-vom-2026-11-01-Zahlungsziel-30-Tage-Scan-final-v2.txt'
$names = @($longName) + (2..4 | ForEach-Object { "invoice-$_.txt" })
foreach ($i in 1..4) {
  [IO.File]::WriteAllText((Join-Path $inbox $names[$i - 1]), "Supplier: Langwierige Musterlieferanten Gesellschaft mit beschränkter Haftung $i`nInvoice ID: LL-2026-$i`nDate: 2026-11-0$i`nCurrency: EUR`nTotal: 1234.56`n")
}

# Pixel helpers for the PNG. They are local to this drive; the shared module is not changed.
function Get-PixelDelta([double[]]$A, [double[]]$B) {
  [Math]::Max([Math]::Abs($A[0] - $B[0]), [Math]::Max([Math]::Abs($A[1] - $B[1]), [Math]::Abs($A[2] - $B[2])))
}
function Get-PixelMean([Drawing.Bitmap]$Bitmap, [int]$X0, [int]$X1, [int]$Y0, [int]$Y1) {
  $sum = [double[]]@(0.0, 0.0, 0.0); $n = 0
  for ($y = $Y0; $y -le $Y1; $y++) {
    for ($x = $X0; $x -le $X1; $x++) {
      $c = $Bitmap.GetPixel($x, $y)
      $sum[0] += $c.R; $sum[1] += $c.G; $sum[2] += $c.B; $n++
    }
  }
  if ($n -eq 0) { throw "No pixels in $X0..$X1 x $Y0..$Y1" }
  , [double[]]@(($sum[0] / $n), ($sum[1] / $n), ($sum[2] / $n))
}
function Get-PixelMaxDelta([Drawing.Bitmap]$Bitmap, [int]$X0, [int]$X1, [int]$Y0, [int]$Y1, [double[]]$Reference) {
  $max = 0.0
  for ($y = $Y0; $y -le $Y1; $y++) {
    for ($x = $X0; $x -le $X1; $x++) {
      $c = $Bitmap.GetPixel($x, $y)
      $d = Get-PixelDelta ([double[]]@($c.R, $c.G, $c.B)) $Reference
      if ($d -gt $max) { $max = $d }
    }
  }
  $max
}

$failures = [Collections.Generic.List[string]]::new()
$app = $null
$previousScale = $null
$stateRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'WindowsFoundry\file-organizer'
$memory = Join-Path $stateRoot 'supplier-memory.tsv'
$memoryBefore = if ([IO.File]::Exists($memory)) { [IO.File]::ReadAllBytes($memory) } else { $null }
$memoryChanged = $false
try {
  if ($ScalePercent -ne 100) { $previousScale = Set-FoundryDpiScale -Percent $ScalePercent }
  $app = Start-FoundryApp -Exe $Exe -Environment @{ FOUNDRY_UI_LANGUAGE = $Language }
  Assert-FoundryForeground $app
  $wp = $app.Window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern)
  $wp.SetWindowVisualState([Windows.Automation.WindowVisualState]::Normal)
  $transform = $app.Window.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern)
  if ($ScalePercent -ne 100) { $work = [FoundryUi.Display]::WorkArea(); $transform.Move($work[0], $work[1]) }   # top left of the work area
  $transform.Resize([int][math]::Round($Width * $f), [int][math]::Round($Height * $f))
  Start-Sleep -Milliseconds 800
  Set-FoundryValue $app 'Folder' $inbox
  Invoke-FoundryButton $app 'Invoices'
  [void](Find-FoundryElement $app 'ConfirmButton' -TimeoutMs 30000)
  [void](Wait-FoundryText $app 'ConfirmTitle' '\S')
  Start-Sleep -Seconds 1   # let the list and form finish layout before the capture

  $shot = Save-FoundryWindowImage $app (Join-Path $Out "confirm-$($Language.ToLower())-$($Width).png")
  $expectedDpi = [int](96 * $ScalePercent / 100)
  if ($shot.Dpi -ne $expectedDpi) { $failures.Add("${Language} at ${Width} px: the app reports $($shot.Dpi) dpi, not $expectedDpi for a $ScalePercent% display") }
  $win = $app.Window.Current.BoundingRectangle
  $panel = (Find-FoundryElement $app 'ConfirmScroll').Current.BoundingRectangle
  $results = (Find-FoundryElement $app 'Results').Current.BoundingRectangle
  $rect = { param($id) (Find-FoundryElement $app $id).Current }
  $geo = [ordered]@{}
  foreach ($id in 'ConfirmTitle', 'SupplierBox', 'IdBox', 'DateBox', 'CurrencyBox', 'TotalBox', 'ConfirmButton', 'SkipButton') {
    $c = & $rect $id
    $r = $c.BoundingRectangle
    # A control with no bounds (for example one scrolled out of its panel) reports an empty rectangle whose edges are
    # infinite, so it is recorded without numbers and the failure says so.
    if ($r.IsEmpty) {
      $failures.Add("${Language} at ${Width} px: $id has no bounds on screen")
      $geo[$id] = [ordered]@{ top = $null; bottom = $null; left = $null; right = $null; offscreen = [bool]$c.IsOffscreen; enabled = [bool]$c.IsEnabled }
    } else {
      $geo[$id] = [ordered]@{ top = [math]::Round($r.Top); bottom = [math]::Round($r.Bottom); left = [math]::Round($r.Left); right = [math]::Round($r.Right); offscreen = [bool]$c.IsOffscreen; enabled = [bool]$c.IsEnabled }
    }
  }

  $inPanel = { param($id) $c = & $rect $id; $r = $c.BoundingRectangle; -not $c.IsOffscreen -and -not $r.IsEmpty -and $r.Top -ge $panel.Top - 1 -and $r.Bottom -le $panel.Bottom + 1 }
  $hidden = @('ConfirmTitle', 'SupplierBox', 'IdBox', 'DateBox', 'CurrencyBox', 'TotalBox' | Where-Object { -not (& $inPanel $_) })
  if ($hidden.Count) { $failures.Add("${Language} at ${Width} px: not fully inside the field panel: $($hidden -join ', ') (panel $panel)") }
  # The results list keeps at least 150 px beside the form. ResultsMinWidth is 160 DIPs (MainWindow.xaml.cs); the measured
  # width is in physical pixels, and 150 leaves room for rounding and window borders. A narrower list is a layout regression.
  if ($results.IsEmpty -or $results.Width -lt [math]::Round(150 * $f)) { $failures.Add("${Language} at ${Width} px: the results list is $([math]::Round($results.Width)) px wide beside the form (at least $([math]::Round(150 * $f)) px)") }

  # The title is one line: a long file name is trimmed at the end (the full name stays its accessible name and tooltip),
  # so it neither pushes the fields below the panel nor runs past the form column.
  $titleHeight = $geo['ConfirmTitle'].bottom - $geo['ConfirmTitle'].top
  if ($titleHeight -gt [math]::Round(40 * $f)) { $failures.Add("${Language} at ${Width} px: the title is $titleHeight px tall (one line is about 30 px), so a long file name wraps and pushes the fields down") }
  if ($rtl) { if ($geo['ConfirmTitle'].left -lt $panel.Left - 1) { $failures.Add("${Language} at ${Width} px: the title runs past the form column") } } elseif ($geo['ConfirmTitle'].right -gt $panel.Right + 1) { $failures.Add("${Language} at ${Width} px: the title runs past the form column") }
  $titleName = [string](Find-FoundryElement $app 'ConfirmTitle').Current.Name
  if ($titleName -cne $longName) { $failures.Add("${Language} at ${Width} px: the title's accessible name is not the full file name (it is '$titleName')") }

  $confirm = (& $rect 'ConfirmButton').BoundingRectangle
  $skip = (& $rect 'SkipButton').BoundingRectangle
  foreach ($pair in @(@('ConfirmButton', $confirm), @('SkipButton', $skip))) {
    $id = $pair[0]; $r = $pair[1]
    if ((& $rect $id).IsOffscreen -or $r.IsEmpty) { $failures.Add("${Language} at ${Width} px: $id is not on screen") }
    elseif ($r.Top -lt $panel.Bottom - 1) { $failures.Add("${Language} at ${Width} px: $id (top $([math]::Round($r.Top))) overlaps the field panel (bottom $([math]::Round($panel.Bottom)))") }
    if (-not $win.IntersectsWith($r) -or $r.Right -gt $win.Right + 1 -or $r.Bottom -gt $win.Bottom + 1) { $failures.Add("${Language} at ${Width} px: $id is outside the window") }
  }
  if (-not $failures.Count -and $confirm.IntersectsWith($skip)) { $failures.Add("${Language} at ${Width} px: Confirm and Skip overlap") }

  $unnamed = @(Get-FoundryAccessibilityIssues $app)
  if ($unnamed.Count) { $failures.Add("${Language} at ${Width} px: $($unnamed.Count) control(s) without an accessible name: $(($unnamed | ForEach-Object { "$($_.Type) $($_.AutomationId)" }) -join ', ')") }

  # Each field must be as tall as the tallest one (a field cut off by the panel reports only its visible part), and
  # Confirm and Skip must end inside the form column.
  $fieldIds = 'SupplierBox', 'IdBox', 'DateBox', 'CurrencyBox', 'TotalBox'
  $tallest = ($fieldIds | ForEach-Object { $geo[$_].bottom - $geo[$_].top } | Measure-Object -Maximum).Maximum
  foreach ($id in $fieldIds) {
    $h = $geo[$id].bottom - $geo[$id].top
    if ($h -lt $tallest - 2) { $failures.Add("${Language} at ${Width} px: $id is cut off by the field panel (visible $h of $tallest px)") }
  }
  foreach ($id in 'ConfirmButton', 'SkipButton') {
    # A button cut off by the window's layout reports a rectangle that ends at the form's edge.
    # Right-to-left, the pinned row starts at the form's right edge, so Confirm reaches the right edge by design; a cut-off button overruns the left edge instead.
    if ($rtl) { if ((& $rect $id).BoundingRectangle.Left -lt $panel.Left + 2) { $failures.Add("${Language} at ${Width} px: $id reaches the form column's left edge, so its label may be cut off") } } elseif ((& $rect $id).BoundingRectangle.Right -gt $panel.Right - 2) { $failures.Add("${Language} at ${Width} px: $id reaches the form column's right edge, so its label may be cut off") }
  }

  # Pixels. The PNG starts at the window's visible frame (DWM), so UI Automation screen coordinates map to it by that
  # origin. Right edge: the pinned row must stay inside the window's padding, so its pixels match the left padding on
  # the same rows. Fields are not judged by pixels: the help text scrolls under the panel's bottom edge, so ink there
  # is expected; a field cut off by that edge is caught by its geometry above.
  $frame = [FoundryUi.Native+RECT]::new()
  if ([FoundryUi.Native]::DwmGetWindowAttribute([IntPtr]$app.Window.Current.NativeWindowHandle, 9, [ref]$frame, 16) -ne 0) { throw 'DwmGetWindowAttribute failed' }
  $edgeInk = $null
  $bmp = [Drawing.Bitmap]::new($shot.Path)
  try {
    if ($confirm.IsEmpty) {
      $failures.Add("${Language} at ${Width} px: the pixel checks were skipped, because a control on the form has no bounds")
    } elseif ($bmp.Width -ne $frame.Right - $frame.Left -or $bmp.Height -ne $frame.Bottom - $frame.Top) {
      $failures.Add("${Language} at ${Width} px: the capture is $($bmp.Width) x $($bmp.Height), not the window's visible frame")
    } else {
      $ox = $frame.Left; $oy = $frame.Top
      # The pinned row at the form column's right edge: a button cut off there leaves its label's ink in those columns.
      $m3 = [int][math]::Round(3 * $f); $m5 = [int][math]::Round(5 * $f); $m6 = [int][math]::Round(6 * $f)
      $m8 = [int][math]::Round(8 * $f); $m16 = [int][math]::Round(16 * $f)
      $rowTop = [int]($confirm.Top - $oy) + $m3; $rowBottom = [int]($confirm.Bottom - $oy) - $m3
      $paper = Get-PixelMean $bmp $m8 $m16 $rowTop $rowBottom
      $colRight = [int]($panel.Right - $ox)
      $edgeInk = if ($rtl) { Get-PixelMaxDelta $bmp ([int]($panel.Left - $ox)) ([int]($panel.Left - $ox) + $m5) $rowTop $rowBottom $paper } else { Get-PixelMaxDelta $bmp ($colRight - $m6) ($colRight - 1) $rowTop $rowBottom $paper }
      if ($edgeInk -gt 40) { $failures.Add("${Language} at ${Width} px: the pinned row runs into the form's $(if ($rtl) { 'left' } else { 'right' }) edge (a pixel differs from the background by $([math]::Round($edgeInk)) of 255)") }
    }
  } finally { $bmp.Dispose() }

  $summary = [ordered]@{
    language = $Language; scalePercent = $ScalePercent; requestedWidth = $Width; windowWidth = [math]::Round($win.Width); windowHeight = [math]::Round($win.Height)
    dpi = $shot.Dpi; image = (Split-Path $shot.Path -Leaf); panel = [ordered]@{ top = [math]::Round($panel.Top); bottom = [math]::Round($panel.Bottom); height = [math]::Round($panel.Height) }
    controls = $geo; hiddenFields = @($hidden); unnamed = $unnamed.Count; title = [ordered]@{ height = $titleHeight; name = $titleName }
    results = [ordered]@{ width = [math]::Round($results.Width) }
    pixels = [ordered]@{ frame = "$($frame.Left),$($frame.Top)"; pinnedRowEdgeDelta = $edgeInk }
  }
} finally {
  if ($app) { Stop-FoundryApp $app }
  if ($null -ne $previousScale) { Set-FoundryDpiScale -Percent $previousScale | Out-Null }
  if ($null -eq $memoryBefore) { if ([IO.File]::Exists($memory)) { Remove-Item $memory; $memoryChanged = $true } }
  elseif (-not [Linq.Enumerable]::SequenceEqual([byte[]]$memoryBefore, [IO.File]::ReadAllBytes($memory))) { [IO.File]::WriteAllBytes($memory, $memoryBefore); $memoryChanged = $true }
  Remove-Item -Recurse -Force $sandbox -ErrorAction SilentlyContinue
}

[ordered]@{
  passed = ($failures.Count -eq 0); failures = @($failures); layout = $summary; supplierMemoryRestored = $memoryChanged
  os = [Environment]::OSVersion.VersionString; arch = $env:PROCESSOR_ARCHITECTURE; ranAt = (Get-Date).ToString('o')
} | ConvertTo-Json -Depth 6 | Set-Content -Path (Join-Path $Out 'long-labels.json') -Encoding utf8
if ($failures.Count) { $failures | ForEach-Object { Write-Host "FAIL $_" }; exit 1 }
Write-Host "PASS: confirm form in $Language at $Width px (panel $([math]::Round($panel.Height)) px high, window $([math]::Round($win.Width)) x $([math]::Round($win.Height)))"
