<#
Release checklist item 4 (docs/releases/file-organizer.md): the confirm form with long localized labels at a 720 px window.

Launches the published Invoice Inbox exe in one display language (FOUNDRY_UI_LANGUAGE, a QA-only override read in
App.xaml.cs, default de-DE: its labels are among the longest of the shipped locales), resized to -Width x -Height
(default 720 x 720, the narrowest width the release gate names for the confirm form), with four invoices read so the
confirm form is open. With real UI Automation geometry (no key presses, no typing) it checks that:
  - the form's title and all five fields (SupplierBox, IdBox, DateBox, CurrencyBox, TotalBox) are on screen, fully
    inside the scrolling field panel (ConfirmScroll), so a value to confirm is never hidden by layout;
  - Confirm and Skip are pinned below that panel (their top edge is at or below the panel's bottom edge), on screen,
    inside the window, and do not overlap each other, so a pinned button never covers a field or another button;
  - every interactive control in the window has an accessible name.
A window PNG is saved for review. UI Automation reports geometry, not text clipping, so this check does not prove a
label is wrapped or unclipped by eye; the PNG is kept for that. The first pass also measures each field's height
so a field that shrinks below one line of text is visible in the summary.
It does not change any Windows setting, so it runs on any desktop of the GitHub runner or a local session.

Usage: pwsh -File long-labels.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>] [-Language de-DE] [-Width 720] [-Height 720]
Exit code 0 means every check passed; the summary is written to <Out>\long-labels.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\long-labels' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-long-labels-ui' }),
  [ValidatePattern('^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$')][string]$Language = 'de-DE',
  [int]$Width = 720,
  [int]$Height = 720
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

$sandbox = Join-Path ([IO.Path]::GetTempPath()) ('invoice-labels-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$inbox = Join-Path $sandbox 'inbox'
New-Item -ItemType Directory -Force -Path $inbox | Out-Null
$inbox = (Get-Item $inbox).FullName
foreach ($i in 1..4) {
  [IO.File]::WriteAllText((Join-Path $inbox "invoice-$i.txt"), "Supplier: Langwierige Musterlieferanten Gesellschaft mit beschränkter Haftung $i`nInvoice ID: LL-2026-$i`nDate: 2026-11-0$i`nCurrency: EUR`nTotal: 1234.56`n")
}

$failures = [Collections.Generic.List[string]]::new()
$app = $null
$stateRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'WindowsFoundry\file-organizer'
$memory = Join-Path $stateRoot 'supplier-memory.tsv'
$memoryBefore = if ([IO.File]::Exists($memory)) { [IO.File]::ReadAllBytes($memory) } else { $null }
$memoryChanged = $false
try {
  $app = Start-FoundryApp -Exe $Exe -Environment @{ FOUNDRY_UI_LANGUAGE = $Language }
  Assert-FoundryForeground $app
  $wp = $app.Window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern)
  $wp.SetWindowVisualState([Windows.Automation.WindowVisualState]::Normal)
  $app.Window.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern).Resize($Width, $Height)
  Start-Sleep -Milliseconds 800
  Set-FoundryValue $app 'Folder' $inbox
  Invoke-FoundryButton $app 'Invoices'
  [void](Find-FoundryElement $app 'ConfirmButton' -TimeoutMs 30000)
  [void](Wait-FoundryText $app 'ConfirmTitle' '\S')
  Start-Sleep -Seconds 1   # let the list and form finish layout before the capture

  $shot = Save-FoundryWindowImage $app (Join-Path $Out "confirm-$($Language.ToLower())-$($Width).png")
  $win = $app.Window.Current.BoundingRectangle
  $panel = (Find-FoundryElement $app 'ConfirmScroll').Current.BoundingRectangle
  $rect = { param($id) (Find-FoundryElement $app $id).Current }
  $geo = [ordered]@{}
  foreach ($id in 'ConfirmTitle', 'SupplierBox', 'IdBox', 'DateBox', 'CurrencyBox', 'TotalBox', 'ConfirmButton', 'SkipButton') {
    $c = & $rect $id
    $r = $c.BoundingRectangle
    $geo[$id] = [ordered]@{ top = [math]::Round($r.Top); bottom = [math]::Round($r.Bottom); left = [math]::Round($r.Left); right = [math]::Round($r.Right); offscreen = [bool]$c.IsOffscreen; enabled = [bool]$c.IsEnabled }
  }

  $inPanel = { param($id) $c = & $rect $id; $r = $c.BoundingRectangle; -not $c.IsOffscreen -and -not $r.IsEmpty -and $r.Top -ge $panel.Top - 1 -and $r.Bottom -le $panel.Bottom + 1 }
  $hidden = @('ConfirmTitle', 'SupplierBox', 'IdBox', 'DateBox', 'CurrencyBox', 'TotalBox' | Where-Object { -not (& $inPanel $_) })
  if ($hidden.Count) { $failures.Add("${Language} at ${Width} px: not fully inside the field panel: $($hidden -join ', ') (panel $panel)") }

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

  $summary = [ordered]@{
    language = $Language; requestedWidth = $Width; windowWidth = [math]::Round($win.Width); windowHeight = [math]::Round($win.Height)
    dpi = $shot.Dpi; image = (Split-Path $shot.Path -Leaf); panel = [ordered]@{ top = [math]::Round($panel.Top); bottom = [math]::Round($panel.Bottom); height = [math]::Round($panel.Height) }
    controls = $geo; hiddenFields = @($hidden); unnamed = $unnamed.Count
  }
} finally {
  if ($app) { Stop-FoundryApp $app }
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
