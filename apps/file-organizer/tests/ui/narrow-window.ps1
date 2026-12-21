<#
Release checklist item 4 (docs/releases/file-organizer.md): the command bar's overflow menu in a narrow window.

In a narrow window some commands move from the command bar into its overflow ("See more") menu. They leave the Tab
order there: the only way to them by keyboard is Tab to the More button, Enter, arrow keys. keyboard-only.ps1 runs
maximized and does not cover this. For each width in -Widths (default 683 px, half of a 1366 px laptop screen, and
500 px), this script launches the published Invoice Inbox exe, sizes the window, then with real key presses only
(SendInput; UI Automation is used only to read focus, values and whether a control is enabled or on screen):
  1. Records which commands are in the bar and which are in the overflow menu.
  2. Folder (typed), Invoice review, Confirm and next for every invoice (Enter), File invoices.
  3. After filing, focus must be on the next step: Save handoff when it is in the bar, otherwise the More button
     (where Save handoff is). Focus must never be left on a control unrelated to the handoff.
  4. Save handoff through the overflow menu when it is there: Escape returns focus to it (or the More button), then
     save a CSV outside the inbox; focus returns the same way.
  5. Undo batches the same way; every invoice must be back.
  6. Opens the overflow menu and walks it with Down: every command that is in the overflow and enabled must be
     reached, named and enabled; Escape returns focus to the More button.
After every key press focus must be inside the app on a named, enabled control. A window PNG is saved per width.

Needs an interactive, unlocked desktop that nobody is using (the app window must be in the foreground; the script
refuses to send a key otherwise). Restores supplier-memory.tsv if a run changed it.

Usage: pwsh -File narrow-window.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>] [-Widths 683,500] [-Height 720]
Exit code 0 means every check passed; the summary is written to <Out>\narrow-window.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\narrow-window' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-narrow-window-ui' }),
  [int[]]$Widths = @(683, 500),
  [int]$Height = 720
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path
$sha = [Security.Cryptography.SHA256]::Create()
function Get-Hash([string]$path) { [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($path))) }

$commands = 'Invoices', 'FileInvoices', 'Handoff', 'Export', 'Scan', 'Move', 'Recovery'
$stateRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'WindowsFoundry\file-organizer'
$memory = Join-Path $stateRoot 'supplier-memory.tsv'
$memoryBefore = if ([IO.File]::Exists($memory)) { [IO.File]::ReadAllBytes($memory) } else { $null }
$log = [Collections.Generic.List[object]]::new()
$script:keys = 0
$script:app = $null

function Write-Step([string]$step, $data) {
  $entry = [ordered]@{ step = $step }
  foreach ($k in $data.Keys) { $entry[$k] = $data[$k] }
  $log.Add($entry)
  Write-Host ("{0}: {1}" -f $step, (($data.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ', '))
}
function Key-Of($f) { if ($f.AutomationId) { $f.AutomationId } else { "$($f.Type):$($f.Name)" } }
function Assert-Focus([string]$after) {
  $f = Get-FoundryFocus $script:app
  if (-not $f.InApp) { throw "After ${after}: focus left the app" }
  if (-not $f.Name.Trim()) { throw "After ${after}: focus is on an unnamed $($f.Type) '$($f.AutomationId)'" }
  if (-not $f.Enabled -or -not $f.Rect) { throw "After ${after}: focus is on a disabled or hidden $($f.Type) '$($f.Name)'" }
  $f
}
function Press([string]$key, [switch]$Shift, [switch]$Ctrl, [int]$SettleMs = 150) {
  Send-FoundryKey $script:app $key -Shift:$Shift -Ctrl:$Ctrl -SettleMs $SettleMs
  $script:keys++
}
function Wait-Until([scriptblock]$condition, [string]$what, [int]$timeoutMs = 60000) {
  $c = [Diagnostics.Stopwatch]::StartNew()
  while (-not (& $condition)) {
    if ($c.ElapsedMilliseconds -gt $timeoutMs) { $f = Get-FoundryFocus $script:app; throw "Timed out waiting for $what; focus: $($f.Type) '$($f.Name)'" }
    Start-Sleep -Milliseconds 50
  }
}
function Find-Now([string]$id) {
  $cond = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
  $script:app.Window.FindFirst([Windows.Automation.TreeScope]::Descendants, $cond)
}
function Test-Element([string]$id) { [bool](Find-Now $id) }
function Test-Enabled([string]$id) { (Find-FoundryElement $script:app $id).Current.IsEnabled }
function Test-InBar([string]$id) {
  <# In the bar: present, on screen and with a size. A command in the closed overflow menu is absent or off screen. #>
  $e = Find-Now $id
  if (-not $e) { return $false }
  $c = $e.Current
  -not $c.IsOffscreen -and -not $c.BoundingRectangle.IsEmpty -and $c.BoundingRectangle.Width -gt 0
}
function Find-More {
  <# The command bar's More button: by its template AutomationId, otherwise a button whose name says "more". #>
  $e = Find-Now 'MoreButton'
  if ($e) { return 'MoreButton' }
  $all = $script:app.Window.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button))
  foreach ($b in $all) { if ($b.Current.Name -match 'more' -and -not $b.Current.IsOffscreen) { return "Button:$($b.Current.Name)" } }
  $null
}
function Wait-FocusKey([string]$key, [string]$after, [int]$timeoutMs = 2000) {
  $c = [Diagnostics.Stopwatch]::StartNew()
  while ((Key-Of (Get-FoundryFocus $script:app)) -ne $key -and $c.ElapsedMilliseconds -lt $timeoutMs) { Start-Sleep -Milliseconds 50 }
  Assert-Focus $after
}
function Tab-To([string]$key, [int]$max = 25) {
  $seen = [Collections.Generic.List[string]]::new()
  for ($i = 0; $i -le $max; $i++) {
    if ((Key-Of (Get-FoundryFocus $script:app)) -eq $key) { return $i }
    Press Tab
    $seen.Add((Key-Of (Assert-Focus "Tab towards $key")))
  }
  throw "$key was not reached within $max Tab presses (stops: $($seen -join ' > '))"
}
function Wait-Typed([string]$text, [string]$what) {
  $c = [Diagnostics.Stopwatch]::StartNew()
  while ($true) {
    $e = [Windows.Automation.AutomationElement]::FocusedElement; $v = $null
    if ($e -and $e.TryGetCurrentPattern([Windows.Automation.ValuePattern]::Pattern, [ref]$v) -and $v.Current.Value -eq $text) { return }
    if ($c.ElapsedMilliseconds -gt 10000) { throw "The $what box did not hold the typed text within 10 s" }
    Start-Sleep -Milliseconds 50
  }
}
function Expected-Home([string]$id) { if ($script:inBar[$id]) { $id } else { $script:more } }
function Use-Command([string]$id) {
  <# Runs a command by keyboard: Tab to it in the bar, or Tab to More, Enter, Down until it has focus. Returns the route. #>
  if ($script:inBar[$id]) { $tabs = Tab-To $id; Press Enter; return "bar, $tabs Tabs" }
  if (-not $script:more) { throw "$id is not in the bar and there is no More button" }
  $tabs = Tab-To $script:more
  Press Enter -SettleMs 400
  $stops = [Collections.Generic.List[string]]::new()
  for ($i = 0; $i -lt 12; $i++) {
    $f = Assert-Focus "the overflow menu towards $id"
    $stops.Add((Key-Of $f))
    if ($f.AutomationId -eq $id) { Press Enter; return "More ($tabs Tabs), $i Down: $($stops -join ' > ')" }
    Press Down
  }
  throw "$id was not reached in the overflow menu (stops: $($stops -join ' > '))"
}

$result = 'failed'; $failure = $null; $widthResults = [Collections.Generic.List[object]]::new()
$sandboxes = [Collections.Generic.List[string]]::new(); $journals = [Collections.Generic.List[string]]::new()
try {
  foreach ($width in $Widths) {
    # A fresh inbox per width: three labeled invoices (no typing needed in the form).
    $sandbox = Join-Path ([IO.Path]::GetTempPath()) ('invoice-narrow-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
    $sandboxes.Add($sandbox)
    $inbox = Join-Path $sandbox 'inbox'
    New-Item -ItemType Directory -Force -Path $inbox | Out-Null
    $inbox = (Get-Item $inbox).FullName
    $journal = Join-Path $stateRoot ('move-journal\' + [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($inbox.ToUpperInvariant()))).Replace('-', ''))
    $journals.Add($journal)
    $hashes = @{}
    foreach ($n in 1..3) {
      $path = Join-Path $inbox "invoice-$n.txt"
      [IO.File]::WriteAllText($path, "Supplier: Narrow Window Supplier`nInvoice ID: NW-$n`nDate: 2026-11-0$n`nCurrency: EUR`nTotal: 10.00`n")
      $hashes["invoice-$n.txt"] = Get-Hash $path
    }
    $countIn = { @($hashes.Keys | Where-Object { [IO.File]::Exists((Join-Path $inbox $_)) }).Count }

    $script:app = Start-FoundryApp -Exe $Exe
    Assert-FoundryForeground $script:app
    $wp = $script:app.Window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern)
    $wp.SetWindowVisualState([Windows.Automation.WindowVisualState]::Normal)
    $script:app.Window.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern).Resize($width, $Height)
    Start-Sleep -Milliseconds 800
    Assert-FoundryForeground $script:app
    $actual = [int]$script:app.Window.Current.BoundingRectangle.Width
    Wait-FocusKey 'Folder' 'launch' | Out-Null

    # 1. Which commands are in the bar.
    $script:inBar = @{}; foreach ($id in $commands) { $script:inBar[$id] = Test-InBar $id }
    $script:more = Find-More
    $overflow = @($commands | Where-Object { -not $script:inBar[$_] })
    Write-Step "w$width-layout" @{ windowWidth = $actual; inBar = (@($commands | Where-Object { $script:inBar[$_] }) -join ' '); overflow = ($overflow -join ' '); more = $script:more }
    if ($overflow.Count -and -not $script:more) { throw "At $width px $($overflow -join ', ') are not in the bar and no More button was found" }

    # 2. Read and confirm every invoice, then file.
    Tab-To 'Folder' | Out-Null
    Press A -Ctrl
    Send-FoundryText $script:app $inbox; $script:keys += $inbox.Length
    Wait-Typed $inbox 'Folder'
    $route = Use-Command 'Invoices'
    Wait-Until { (Test-Element 'ConfirmButton') -and (Test-Enabled 'Invoices') } 'the invoices to be read'
    Start-Sleep -Milliseconds 300
    for ($i = 1; $i -le 3; $i++) {
      $f = Assert-Focus "confirming invoice $i"
      if ($f.AutomationId -notmatch '^(SupplierBox|IdBox|DateBox|CurrencyBox|TotalBox|ConfirmButton)$') { throw "Before confirming invoice $i focus is on '$($f.Name)', not in the confirm form" }
      Press Enter -SettleMs 300
    }
    Wait-Until { Test-Enabled 'FileInvoices' } 'File invoices to be enabled' 10000
    $fileRoute = Use-Command 'FileInvoices'
    Wait-Until { Test-Element 'PrimaryButton' } 'the filing dialog'
    Tab-To 'PrimaryButton' 6 | Out-Null
    Press Enter
    Wait-Until { (& $countIn) -eq 0 -and (Test-Enabled 'Invoices') } 'every invoice to be filed'

    # 3. Focus after filing: Save handoff, or the More button that holds it.
    $want = Expected-Home 'Handoff'
    $f = Wait-FocusKey $want 'filing'
    Write-Step "w$width-filed" @{ invoicesRoute = $route; fileRoute = $fileRoute; focusAfter = (Key-Of $f); expected = $want }
    if ((Key-Of $f) -ne $want) { throw "At $width px after filing focus is on '$($f.Name)' ($(Key-Of $f)), not on $want" }

    # 4. Save handoff: Escape, then save.
    $target = Join-Path $sandbox 'handoff.csv'
    $handoffRoute = Use-Command 'Handoff'
    Wait-Until { Test-Element 'PrimaryButton' } 'the Save handoff dialog'
    Press Escape -SettleMs 400
    Wait-Until { -not (Test-Element 'PrimaryButton') } 'Escape to close the Save handoff dialog' 5000
    $f = Wait-FocusKey $want 'Escape on Save handoff'
    if ((Key-Of $f) -ne $want) { throw "At $width px Escape on Save handoff left focus on '$($f.Name)' ($(Key-Of $f)), not on $want" }
    Use-Command 'Handoff' | Out-Null
    Wait-Until { Test-Element 'PrimaryButton' } 'the Save handoff dialog'
    for ($i = 0; $i -lt 6 -and (Get-FoundryFocus $script:app).Type -ne 'Edit'; $i++) { Press Tab; Assert-Focus 'Tab to the CSV path' | Out-Null }
    if ((Get-FoundryFocus $script:app).Type -ne 'Edit') { throw 'The CSV path box was not reached with Tab' }
    Press A -Ctrl
    Send-FoundryText $script:app $target; $script:keys += $target.Length
    Wait-Typed $target 'CSV path'
    $saveTabs = Tab-To 'PrimaryButton' 6
    Press Enter
    Wait-Until { [IO.File]::Exists($target) -and (Test-Enabled 'Invoices') } 'the handoff CSV to be saved' 20000
    $f = Wait-FocusKey $want 'saving the handoff CSV'
    Write-Step "w$width-handoff" @{ route = $handoffRoute; tabsToSave = $saveTabs; focusAfter = (Key-Of $f); expected = $want }
    if ((Key-Of $f) -ne $want) { throw "At $width px after saving the handoff focus is on '$($f.Name)' ($(Key-Of $f)), not on $want" }

    # 5. Undo batches.
    $undoRoute = Use-Command 'Recovery'
    Wait-Until { Test-Element 'PrimaryButton' } 'the undo dialog'
    Tab-To 'PrimaryButton' 6 | Out-Null
    Press Enter
    Wait-Until { (& $countIn) -eq 3 -and (Test-Enabled 'Invoices') } 'every invoice to be restored'
    foreach ($k in $hashes.Keys) { if ((Get-Hash (Join-Path $inbox $k)) -ne $hashes[$k]) { throw "$k changed content after the undo" } }
    $wantUndo = Expected-Home 'Recovery'
    $f = Wait-FocusKey $wantUndo 'undo'
    Write-Step "w$width-undo" @{ route = $undoRoute; focusAfter = (Key-Of $f); expected = $wantUndo }
    if ((Key-Of $f) -ne $wantUndo) { throw "At $width px after the undo focus is on '$($f.Name)' ($(Key-Of $f)), not on $wantUndo" }

    # 6. Walk the overflow menu.
    $menu = @()
    if ($script:more) {
      Tab-To $script:more | Out-Null
      Press Enter -SettleMs 400
      $stops = [Collections.Generic.List[string]]::new()
      for ($i = 0; $i -lt 15; $i++) {
        $k = Key-Of (Assert-Focus "Down in the overflow menu")
        if ($stops.Contains($k)) { break }
        $stops.Add($k)
        Press Down
      }
      $menu = $stops.ToArray()
      $enabledOverflow = @($overflow | Where-Object { (Find-Now $_) -and (Find-Now $_).Current.IsEnabled })
      $missing = @($enabledOverflow | Where-Object { $menu -notcontains $_ })
      Press Escape -SettleMs 400
      $f = Wait-FocusKey $script:more 'Escape in the overflow menu'
      Write-Step "w$width-menu" @{ stops = ($menu -join ' > '); enabledInOverflow = ($enabledOverflow -join ' '); focusAfterEscape = (Key-Of $f) }
      if ($missing.Count) { throw "At $width px not reachable in the overflow menu: $($missing -join ', ') (stops: $($menu -join ' > '))" }
      if ((Key-Of $f) -ne $script:more) { throw "At $width px Escape in the overflow menu left focus on '$($f.Name)'" }
    }
    $shot = Save-FoundryWindowImage $script:app (Join-Path $Out "narrow-$width.png")
    $issues = @(Get-FoundryAccessibilityIssues $script:app)
    if ($issues.Count) { throw "Unnamed controls at $width px: $(($issues | ForEach-Object { "$($_.Type) $($_.AutomationId)" }) -join ', ')" }
    $widthResults.Add([ordered]@{ width = $width; windowWidth = $actual; overflow = $overflow; more = $script:more; menu = $menu; image = $shot.Path })
    Stop-FoundryApp $script:app; $script:app = $null
  }
  $result = 'passed'
} catch {
  $failure = $_.Exception.Message
  Write-Host "FAILED: $failure"
  if ($script:app) { try { [void](Save-FoundryWindowImage $script:app (Join-Path $Out 'failure.png')) } catch {} }
} finally {
  if ($script:app -and -not $script:app.Process.HasExited) { Stop-FoundryApp $script:app }
  $memoryAfter = if ([IO.File]::Exists($memory)) { [IO.File]::ReadAllBytes($memory) } else { $null }
  $memoryChanged = -not (($null -eq $memoryBefore -and $null -eq $memoryAfter) -or
    ($null -ne $memoryBefore -and $null -ne $memoryAfter -and [Convert]::ToBase64String($memoryBefore) -eq [Convert]::ToBase64String($memoryAfter)))
  if ($memoryChanged) { if ($null -eq $memoryBefore) { Remove-Item -LiteralPath $memory -Force } else { [IO.File]::WriteAllBytes($memory, $memoryBefore) } }
  [ordered]@{
    result = $result; failure = $failure; widths = $widthResults; keystrokes = $script:keys; exe = $Exe; supplierMemoryChanged = $memoryChanged
    os = [Environment]::OSVersion.VersionString; ranAt = (Get-Date).ToString('o'); steps = $log
  } | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 (Join-Path $Out 'narrow-window.json')
  if ($result -eq 'passed') {
    foreach ($p in @($journals) + @($sandboxes)) { Remove-Item -LiteralPath $p -Recurse -Force -ErrorAction SilentlyContinue }
  } else { Write-Host "Kept for inspection: $($sandboxes -join ', ')" }
}
if ($result -ne 'passed') { exit 1 }
