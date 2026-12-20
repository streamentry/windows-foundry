<#
Release checklist item 4 (docs/releases/file-organizer.md): the core invoice task with the keyboard only.

Drives the published Invoice Inbox exe with real key presses (SendInput: Tab, Shift+Tab, Enter, Escape, Ctrl+A and
typed text). No UI Automation pattern is invoked; UI Automation is used only to read which element has focus, the
status line and whether a control is enabled. Steps:
  0. At launch focus must already be on Folder, the first thing to fill in.
  1. Tab through the whole window and back with Shift+Tab: the order must be a closed loop (no trap), the reverse
     order must match, and every stop must be named, enabled and on screen. A PNG of the window is saved per stop
     for a person to check that the focus rectangle is visible (not judged by this script).
  2. Type the inbox path into Folder; Invoice review (Enter). Focus must land in the confirm form: the first empty
     field, otherwise "Confirm and next".
  3. Confirm every invoice with Enter, typing the supplier where the document has none. After each Enter focus must
     stay in the confirm form.
  4. File invoices (Enter); Escape must close the dialog with nothing filed and return focus to File invoices;
     Enter reopens it; Tab to File, Enter. Focus must then be on Save handoff, the next step.
  4b. Save handoff (Enter): Escape must return focus to Save handoff; Enter again, type a CSV path outside the inbox,
     wait until the box holds it, Tab once to Save (the next stop), Enter: the CSV must exist and focus must be back on Save handoff. The same for Reconciliation CSV
     (Export): focus back on it after Escape and after saving.
  5. Undo batches (Enter, within a few Tabs of Reconciliation CSV), Tab to the undo button, Enter: every invoice must be
     back and focus must be on Undo batches again.
  6. Settings (Enter): focus must enter the flyout (on the usage switch when it is enabled; a build without telemetry
     values disables it) and reach the privacy link; Escape must return focus to Settings.
     The switch and the link are never activated.
  7. Preview (Enter): focus must land on Move. Move (Enter), Escape: nothing moved and focus back on Move; Enter, Tab
     to Move in the dialog, Enter: every file moved and focus on Undo batches; undo it as in step 5, focus on Undo batches.
After every key press focus must be inside the app, on a named control. Each invoice is checked by path and SHA-256
after filing and after the undo. The script restores supplier-memory.tsv if a run changed it and records whether it did.

Needs an interactive, unlocked desktop that nobody is using: the app window must be in the foreground, and the
script refuses to send a key when it is not. It waits for the desktop to be idle for -IdleSeconds first.

-Maximize maximizes the window before step 0 (default on GitHub Actions, where the window opens 754 px wide and
Undo batches and the CSV commands sit in the command bar's overflow menu, which this drive does not cover).

Usage: powershell -File keyboard-only.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>] [-IdleSeconds 60] [-Maximize]
Exit code 0 means every check passed; the summary is written to <Out>\keyboard-only.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'invoice-keyboard-only-ui'),
  [int]$IdleSeconds = 60,
  [switch]$Maximize = [bool]$env:GITHUB_ACTIONS
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

Add-Type -Namespace KeyboardOnly -Name Idle -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
[DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
public static double Seconds() { var i = new LASTINPUTINFO { cbSize = 8 }; GetLastInputInfo(ref i); return unchecked((uint)System.Environment.TickCount - i.dwTime) / 1000.0; }
'@
$clock = [Diagnostics.Stopwatch]::StartNew()
while ([KeyboardOnly.Idle]::Seconds() -lt $IdleSeconds) {
  if ($clock.Elapsed.TotalMinutes -gt 30) { throw "The desktop was in use for 30 minutes; not sending keys while someone works" }
  Start-Sleep -Seconds 5
}

$sandbox = Join-Path ([IO.Path]::GetTempPath()) ('invoice-keyboard-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$inbox = Join-Path $sandbox 'inbox'
New-Item -ItemType Directory -Force -Path $inbox | Out-Null
$inbox = (Get-Item $inbox).FullName
$month = Join-Path $inbox 'Filed\2026-11'
$sha = [Security.Cryptography.SHA256]::Create()
function Get-Hash([string]$path) { [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($path))) }

# Three fully labeled invoices and one with no supplier label: suppliers are never guessed, so it must be typed.
$typedSupplier = 'Keyboard Typed Supplier'
$fixtures = @(
  @{ Name = 'invoice-1.txt'; Supplier = 'Keyboard Check Supplier'; Id = 'KB-1'; Day = '2026-11-03' }
  @{ Name = 'invoice-2.txt'; Supplier = $null; Id = 'KB-2'; Day = '2026-11-04' }
  @{ Name = 'invoice-3.txt'; Supplier = 'Keyboard Check Supplier'; Id = 'KB-3'; Day = '2026-11-05' }
  @{ Name = 'invoice-4.txt'; Supplier = 'Keyboard Check Supplier'; Id = 'KB-4'; Day = '2026-11-06' }
)
$expected = @{}
foreach ($f in $fixtures) {
  $path = Join-Path $inbox $f.Name
  $text = $(if ($f.Supplier) { "Supplier: $($f.Supplier)`n" } else { '' }) + "Invoice ID: $($f.Id)`nDate: $($f.Day)`nCurrency: EUR`nTotal: 42.50`n"
  [IO.File]::WriteAllText($path, $text)
  $supplier = if ($f.Supplier) { $f.Supplier } else { $typedSupplier }
  $expected[$f.Name] = @{ Hash = (Get-Hash $path); Filed = (Join-Path $month "$($f.Day) $supplier $($f.Id).txt") }
}
$count = $fixtures.Count

$stateRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'WindowsFoundry\file-organizer'
$journal = Join-Path $stateRoot ('move-journal\' + [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($inbox.ToUpperInvariant()))).Replace('-', ''))
$memory = Join-Path $stateRoot 'supplier-memory.tsv'
$memoryBefore = if ([IO.File]::Exists($memory)) { [IO.File]::ReadAllBytes($memory) } else { $null }

$formIds = 'SupplierBox', 'IdBox', 'DateBox', 'CurrencyBox', 'TotalBox', 'ConfirmButton'
$log = [Collections.Generic.List[object]]::new()
$script:keys = 0
function Write-Step([string]$step, $data) {
  $entry = [ordered]@{ step = $step }
  foreach ($k in $data.Keys) { $entry[$k] = $data[$k] }
  $log.Add($entry)
  Write-Host ("{0}: {1}" -f $step, (($data.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ', '))
}

function Assert-Focus($app, [string]$after) {
  <# Focus must be inside the app on a named, enabled, on-screen control. Returns the focus record. #>
  $f = Get-FoundryFocus $app
  if (-not $f.InApp) { throw "After ${after}: focus left the app" }
  if (-not $f.Name.Trim()) { throw "After ${after}: focus is on an unnamed $($f.Type) '$($f.AutomationId)'" }
  if (-not $f.Enabled -or $f.Offscreen -or -not $f.Rect) { throw "After ${after}: focus is on a disabled or hidden $($f.Type) '$($f.Name)'" }
  $f
}

function Press($app, [string]$key, [switch]$Shift, [switch]$Ctrl, [int]$SettleMs = 150) {
  Send-FoundryKey $app $key -Shift:$Shift -Ctrl:$Ctrl -SettleMs $SettleMs
  $script:keys++
}

function Wait-Typed([string]$text, [string]$what, [int]$timeoutMs = 10000) {
  <# Typed keys are processed asynchronously. Wait until the focused box holds the whole text, so the next key
     (Tab) is not handled while the text is still arriving and the focus log shows stale stops. #>
  $c = [Diagnostics.Stopwatch]::StartNew()
  while ($true) {
    $e = [Windows.Automation.AutomationElement]::FocusedElement
    $v = $null
    if ($e -and $e.TryGetCurrentPattern([Windows.Automation.ValuePattern]::Pattern, [ref]$v) -and $v.Current.Value -eq $text) { return $c.ElapsedMilliseconds }
    if ($c.ElapsedMilliseconds -gt $timeoutMs) { throw "The $what box did not hold the typed text within $timeoutMs ms" }
    Start-Sleep -Milliseconds 50
  }
}

function Get-FocusId($app) { (Get-FoundryFocus $app).AutomationId }

function Wait-Focus($app, [string]$id, [string]$after, [int]$timeoutMs = 2000) {
  <# The app moves focus once its work is done; allow it up to two seconds, then return the checked focus. #>
  $c = [Diagnostics.Stopwatch]::StartNew()
  while ((Get-FocusId $app) -ne $id -and $c.ElapsedMilliseconds -lt $timeoutMs) { Start-Sleep -Milliseconds 50 }
  Assert-Focus $app $after
}

function Tab-To($app, [string]$id, [int]$max = 25) {
  <# Tab (forward) until the control with this AutomationId has focus; every stop is checked. Returns the tab count. #>
  $seen = [Collections.Generic.List[string]]::new()
  for ($i = 0; $i -le $max; $i++) {
    if ((Get-FocusId $app) -eq $id) { $script:lastStops = $seen -join ' > '; return $i }
    Press $app Tab
    $f = Assert-Focus $app "Tab towards $id"
    $seen.Add($(if ($f.AutomationId) { $f.AutomationId } else { "$($f.Type):$($f.Name)" }))
  }
  throw "$id was not reached within $max Tab presses (stops: $($seen -join ' > '))"
}

function Wait-Until([scriptblock]$condition, [string]$what, [int]$timeoutMs = 60000) {
  $c = [Diagnostics.Stopwatch]::StartNew()
  while (-not (& $condition)) {
    if ($c.ElapsedMilliseconds -gt $timeoutMs) {
      $f = Get-FoundryFocus $app
      throw "Timed out waiting for $what; focus: $($f.Type) '$($f.Name)'; status: $(Get-FoundryValue $app 'Status')"
    }
    Start-Sleep -Milliseconds 50
  }
}

function Test-Element($app, [string]$id) {
  $cond = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
  $e = $app.Window.FindFirst([Windows.Automation.TreeScope]::Descendants, $cond)
  [bool]$e
}

function Test-Enabled($app, [string]$id) { (Find-FoundryElement $app $id).Current.IsEnabled }

function Get-Placement {
  $original = 0; $filed = 0
  foreach ($name in $expected.Keys) {
    $a = Join-Path $inbox $name; $b = $expected[$name].Filed
    $atA = [IO.File]::Exists($a); $atB = [IO.File]::Exists($b)
    if ($atA -eq $atB) { throw "$name is at $(if ($atA) { 'both paths' } else { 'neither path' }) (expected filed name: $b)" }
    $path = if ($atA) { $a } else { $b }
    if ((Get-Hash $path) -ne $expected[$name].Hash) { throw "$name changed content at $path" }
    if ($atA) { $original++ } else { $filed++ }
  }
  $extra = @(Get-ChildItem -LiteralPath $inbox -Recurse -File | Where-Object {
    $n = $_.FullName; -not ($expected.Keys | Where-Object { $n -eq (Join-Path $inbox $_) -or $n -eq $expected[$_].Filed }) })
  if ($extra.Count) { throw "Unexpected files in the inbox: $($extra.FullName -join ', ')" }
  @{ Original = $original; Filed = $filed }
}

function Get-TabCycle($app, [switch]$Backward, [string]$shots) {
  <# Presses Tab (or Shift+Tab) until a stop repeats; returns the AutomationIds (or names) in order. #>
  $order = [Collections.Generic.List[string]]::new()
  for ($i = 0; $i -lt 40; $i++) {
    Press $app Tab -Shift:$Backward
    $f = Assert-Focus $app "$(if ($Backward) { 'Shift+' })Tab $($i + 1)"
    $key = if ($f.AutomationId) { $f.AutomationId } else { "$($f.Type):$($f.Name)" }
    if ($order.Count -and $key -eq $order[0]) { return , $order.ToArray() }
    if ($order.Contains($key)) { throw "Focus cycle is not a loop: $key repeated before returning to $($order[0]) ($($order -join ' > '))" }
    $order.Add($key)
    if ($shots) { [void](Save-FoundryWindowImage $app (Join-Path $shots ('{0:D2}-{1}.png' -f $order.Count, ($key -replace '[^\w-]', '_')))) }
  }
  throw "No focus loop within 40 presses: $($order -join ' > ')"
}

$result = 'failed'
$failure = $null
$app = $null
try {
  if ([IO.Directory]::Exists($journal)) { throw "A journal already exists for the temporary inbox: $journal" }
  $app = Start-FoundryApp -Exe $Exe
  Assert-FoundryForeground $app
  if ($Maximize) {
    $app.Window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([Windows.Automation.WindowVisualState]::Maximized)
    Start-Sleep -Milliseconds 500
    Assert-FoundryForeground $app
  }
  Start-Sleep -Milliseconds 500

  # 0. Focus at launch.
  $f = Wait-Focus $app 'Folder' 'launch'
  Write-Step 'launch' @{ focus = $f.AutomationId }
  if ($f.AutomationId -ne 'Folder') { throw "At launch focus is on '$($f.Name)' ($($f.AutomationId)), not on Folder" }

  # 1. Focus order, forward and backward.
  $forward = Get-TabCycle $app -shots (Join-Path $Out 'focus')
  $backward = Get-TabCycle $app -Backward
  $required = 'SettingsButton', 'Folder', 'DateOrder', 'Invoices', 'Scan', 'Recovery'
  $missing = @($required | Where-Object { $forward -notcontains $_ })
  if ($missing.Count) { throw "Not reachable with Tab: $($missing -join ', ') (order: $($forward -join ' > '))" }
  # Shift+Tab must visit the same stops.
  if ((@($forward | Sort-Object) -join '|') -ne (@($backward | Sort-Object) -join '|')) { throw "Shift+Tab visits different stops: $($backward -join ' > ')" }
  Write-Step 'focus-order' @{ forward = ($forward -join ' > '); backward = ($backward -join ' > ') }

  # 2. Folder, then Invoice review.
  Tab-To $app 'Folder' | Out-Null
  Press $app A -Ctrl
  Send-FoundryText $app $inbox; $script:keys += $inbox.Length
  if ((Get-FoundryValue $app 'Folder') -ne $inbox) { throw "Folder box holds '$(Get-FoundryValue $app 'Folder')'" }
  $tabs = Tab-To $app 'Invoices'
  Press $app Enter
  Wait-Until { (Test-Element $app 'ConfirmButton') -and (Test-Enabled $app 'Invoices') } 'the invoices to be read'
  Start-Sleep -Milliseconds 300
  $f = Assert-Focus $app 'Invoice review'
  Write-Step 'invoices-read' @{ tabsFromFolder = $tabs; focus = $f.AutomationId; status = (Get-FoundryValue $app 'Status') }
  if ($formIds -notcontains $f.AutomationId) { throw "After Invoice review focus is on '$($f.Name)' ($($f.AutomationId)), not in the confirm form; Enter would not confirm" }
  $issues = @(Get-FoundryAccessibilityIssues $app)
  if ($issues.Count) { throw "Unnamed controls in the confirm form: $(($issues | ForEach-Object { "$($_.Type) $($_.AutomationId)" }) -join ', ')" }

  # 3. Confirm each invoice with Enter; type the missing supplier.
  $typed = 0
  for ($i = 1; $i -le $count; $i++) {
    $f = Assert-Focus $app "confirming invoice $i"
    if ($formIds -notcontains $f.AutomationId) { throw "Before confirming invoice ${i} focus is on '$($f.Name)', not in the confirm form" }
    if ($f.Type -eq 'Edit' -and -not (Get-FoundryValue $app $f.AutomationId)) {
      if ($f.AutomationId -ne 'SupplierBox') { throw "Invoice $i has an unexpected empty field: $($f.AutomationId)" }
      Send-FoundryText $app $typedSupplier; $script:keys += $typedSupplier.Length; $typed++
    }
    $title = Get-FoundryValue $app 'ConfirmTitle'
    Press $app Enter -SettleMs 300
    $f = Assert-Focus $app "Enter on invoice $i"
    Write-Step "confirmed-$i" @{ invoice = $title; focusAfter = $f.AutomationId }
    if ($i -lt $count -and $formIds -notcontains $f.AutomationId) { throw "After confirming invoice ${i} focus is on '$($f.Name)', not in the confirm form" }
  }
  if ($typed -ne 1) { throw "Expected to type one missing supplier; typed $typed" }
  Wait-Until { Test-Enabled $app 'FileInvoices' } 'File invoices to be enabled' 10000

  # 4. File invoices: Escape cancels; then Tab to File and Enter.
  $tabs = Tab-To $app 'FileInvoices'
  Press $app Enter
  Wait-Until { Test-Element $app 'PrimaryButton' } 'the filing dialog'
  $f = Assert-Focus $app 'File invoices'
  $dialogFocus = $f.AutomationId
  Press $app Escape -SettleMs 400
  Wait-Until { -not (Test-Element $app 'PrimaryButton') } 'Escape to close the filing dialog' 5000
  $p = Get-Placement
  if ($p.Filed -ne 0) { throw "Escape on the filing dialog filed $($p.Filed) invoices" }
  $f = Wait-Focus $app 'FileInvoices' 'Escape on the filing dialog'
  $focusAfterEscape = $f.AutomationId
  if ($focusAfterEscape -ne 'FileInvoices') { throw "Escape on the filing dialog left focus on '$($f.Name)' ($focusAfterEscape), not on File invoices" }
  Press $app Enter
  Wait-Until { Test-Element $app 'PrimaryButton' } 'the filing dialog'
  $dialogTabs = Tab-To $app 'PrimaryButton' 6
  Press $app Enter
  Wait-Until { (Get-Placement).Filed -eq $count -and (Test-Enabled $app 'Recovery') } 'every invoice to be filed'
  $f = Wait-Focus $app 'Handoff' 'filing'
  Write-Step 'filed' @{ tabsToFile = $tabs; dialogFocus = $dialogFocus; focusAfterEscape = $focusAfterEscape; tabsToFileButton = $dialogTabs; focusAfter = $f.AutomationId }
  if ($f.AutomationId -ne 'Handoff') { throw "After filing focus is on '$($f.Name)' ($($f.AutomationId)), not on Save handoff" }

  # 4b. Save handoff and Reconciliation CSV: Escape, then save to a path outside the inbox.
  foreach ($csv in @(@{ Id = 'Handoff'; File = 'handoff.csv' }, @{ Id = 'Export'; File = 'reconciliation.csv' })) {
    $id = $csv.Id
    $target = Join-Path $sandbox $csv.File
    $tabs = Tab-To $app $id
    Press $app Enter
    Wait-Until { Test-Element $app 'PrimaryButton' } "the $id dialog"
    Press $app Escape -SettleMs 400
    Wait-Until { -not (Test-Element $app 'PrimaryButton') } "Escape to close the $id dialog" 5000
    if ([IO.File]::Exists($target)) { throw "Escape on the $id dialog saved $target" }
    $f = Wait-Focus $app $id "Escape on the $id dialog"
    $focusAfterEscape = $f.AutomationId
    if ($focusAfterEscape -ne $id) { throw "Escape on the $id dialog left focus on '$($f.Name)' ($focusAfterEscape)" }
    Press $app Enter
    Wait-Until { Test-Element $app 'PrimaryButton' } "the $id dialog"
    $pathStops = [Collections.Generic.List[string]]::new()
    $f = Assert-Focus $app "the $id dialog"
    $pathStops.Add($(if ($f.AutomationId) { $f.AutomationId } else { "$($f.Type):$($f.Name)" }))
    for ($i = 0; $i -lt 6 -and (Get-FoundryFocus $app).Type -ne 'Edit'; $i++) {
      Press $app Tab
      $f = Assert-Focus $app "Tab to the $id path"
      $pathStops.Add($(if ($f.AutomationId) { $f.AutomationId } else { "$($f.Type):$($f.Name)" }))
    }
    $f = Assert-Focus $app "the $id dialog"
    if ($f.Type -ne 'Edit') { throw "The CSV path box in the $id dialog was not reached with Tab" }
    Press $app A -Ctrl
    Send-FoundryText $app $target; $script:keys += $target.Length
    $typedMs = Wait-Typed $target "$id path"
    $dialogTabs = Tab-To $app 'PrimaryButton' 6
    # Path box, Save, Cancel: Save is the next stop. More stops would mean focus left the box's dialog order.
    if ($dialogTabs -ne 1) { throw "Save is $dialogTabs Tabs from the path box in the $id dialog, not 1 (stops: $script:lastStops)" }
    Press $app Enter
    Wait-Until { [IO.File]::Exists($target) -and (Test-Enabled $app $id) } "the $id CSV to be saved" 20000
    $f = Wait-Focus $app $id "saving the $id CSV"
    Write-Step "saved-$id" @{ tabsTo = $tabs; focusAfterEscape = $focusAfterEscape; tabsToSave = $dialogTabs; stopsToPath = ($pathStops -join ' > '); stopsToSave = $script:lastStops; typedMs = $typedMs; focusAfter = $f.AutomationId }
    if ($f.AutomationId -ne $id) { throw "After saving the $id CSV focus is on '$($f.Name)' ($($f.AutomationId)), not back on it" }
  }
  $p = Get-Placement
  if ($p.Filed -ne $count) { throw "Saving the CSV files changed the filed invoices: $($p.Filed) of $count filed" }

  # 5. Undo batches.
  $tabs = Tab-To $app 'Recovery'
  if ($tabs -gt 5) { throw "Undo batches is $tabs Tabs from Reconciliation CSV" }
  Press $app Enter
  Wait-Until { Test-Element $app 'PrimaryButton' } 'the undo dialog'
  $dialogTabs = Tab-To $app 'PrimaryButton' 6
  Press $app Enter
  Wait-Until { (Get-Placement).Original -eq $count -and (Test-Enabled $app 'Recovery') } 'every invoice to be restored'
  $f = Wait-Focus $app 'Recovery' 'undo'
  Write-Step 'undone' @{ tabsToUndo = $tabs; tabsToUndoButton = $dialogTabs; focusAfter = $f.AutomationId }
  if ($f.AutomationId -ne 'Recovery') { throw "After the undo focus is on '$($f.Name)' ($($f.AutomationId)), not on Undo batches" }

  # 6. Settings flyout: in and out by keyboard, nothing activated.
  Tab-To $app 'SettingsButton' | Out-Null
  Press $app Enter -SettleMs 500
  $inFlyout = [Collections.Generic.List[string]]::new()
  $f = Assert-Focus $app 'Settings'
  $inFlyout.Add($(if ($f.AutomationId) { $f.AutomationId } else { $f.Name }))
  for ($i = 0; $i -lt 4 -and $f.Type -ne 'Hyperlink'; $i++) {
    Press $app Tab
    $f = Assert-Focus $app 'Tab in Settings'
    $inFlyout.Add($(if ($f.AutomationId) { $f.AutomationId } else { $f.Name }))
  }
  # A build without telemetry values disables the switch (by design), and a disabled control takes no focus.
  $switchEnabled = (Find-FoundryElement $app 'ShareUsageToggle').Current.IsEnabled
  if ($switchEnabled -and $inFlyout[0] -ne 'ShareUsageToggle') { throw "Settings did not move focus to the usage switch: $($inFlyout -join ' > ')" }
  if ($f.Type -ne 'Hyperlink') { throw "The privacy link was not reached with Tab: $($inFlyout -join ' > ')" }
  Press $app Escape -SettleMs 400
  $f = Assert-Focus $app 'Escape in Settings'
  Write-Step 'settings' @{ order = ($inFlyout -join ' > '); usageSwitchEnabled = $switchEnabled; focusAfterEscape = $f.AutomationId }
  if ($f.AutomationId -ne 'SettingsButton') { throw "Escape from Settings left focus on '$($f.Name)'" }

  # 7. Preview, Move (Escape, then move), undo.
  $tabs = Tab-To $app 'Scan'
  Press $app Enter
  Wait-Until { (Test-Enabled $app 'Move') -and (Test-Enabled $app 'Scan') } 'the preview'
  $f = Wait-Focus $app 'Move' 'Preview'
  $focusAfterPreview = $f.AutomationId
  if ($focusAfterPreview -ne 'Move') { throw "After Preview focus is on '$($f.Name)' ($focusAfterPreview), not on Move" }
  Press $app Enter
  Wait-Until { Test-Element $app 'PrimaryButton' } 'the move dialog'
  Press $app Escape -SettleMs 400
  Wait-Until { -not (Test-Element $app 'PrimaryButton') } 'Escape to close the move dialog' 5000
  if ((Get-Placement).Original -ne $count) { throw "Escape on the move dialog moved files" }
  $f = Wait-Focus $app 'Move' 'Escape on the move dialog'
  $focusAfterEscape = $f.AutomationId
  if ($focusAfterEscape -ne 'Move') { throw "Escape on the move dialog left focus on '$($f.Name)' ($focusAfterEscape), not on Move" }
  Press $app Enter
  Wait-Until { Test-Element $app 'PrimaryButton' } 'the move dialog'
  $dialogTabs = Tab-To $app 'PrimaryButton' 6
  Press $app Enter
  $left = { @($expected.Keys | Where-Object { [IO.File]::Exists((Join-Path $inbox $_)) }).Count }
  Wait-Until { (& $left) -eq 0 -and (Test-Enabled $app 'Recovery') } 'every file to be moved'
  $f = Wait-Focus $app 'Recovery' 'Move'
  $focusAfterMove = $f.AutomationId
  if ($focusAfterMove -ne 'Recovery') { throw "After Move focus is on '$($f.Name)' ($focusAfterMove), not on Undo batches" }
  Press $app Enter
  Wait-Until { Test-Element $app 'PrimaryButton' } 'the undo dialog after Move'
  $undoTabs = Tab-To $app 'PrimaryButton' 6
  Press $app Enter
  Wait-Until { (& $left) -eq $count -and (Test-Enabled $app 'Recovery') } 'every moved file to be restored'
  $p = Get-Placement
  if ($p.Original -ne $count) { throw "After undoing the move $($p.Original) of $count files are back" }
  $f = Wait-Focus $app 'Recovery' 'undoing the move'
  Write-Step 'preview-move-undo' @{ tabsToPreview = $tabs; focusAfterPreview = $focusAfterPreview; focusAfterEscape = $focusAfterEscape; tabsToMove = $dialogTabs; focusAfterMove = $focusAfterMove; tabsToUndo = $undoTabs; focusAfterUndo = $f.AutomationId }
  if ($f.AutomationId -ne 'Recovery') { throw "After undoing the move focus is on '$($f.Name)' ($($f.AutomationId)), not on Undo batches" }

  Stop-FoundryApp $app
  $unfinished = @(Get-ChildItem $journal -Directory -ErrorAction SilentlyContinue | Where-Object { -not (Test-Path (Join-Path $_.FullName 'finished')) })
  if ($unfinished.Count) { throw "Unfinished batches left in the journal: $($unfinished.Name -join ', ')" }
  $result = 'passed'
} catch {
  $failure = $_.Exception.Message
  Write-Host "FAILED: $failure"
} finally {
  if ($app -and -not $app.Process.HasExited) { Stop-FoundryApp $app }
  $memoryAfter = if ([IO.File]::Exists($memory)) { [IO.File]::ReadAllBytes($memory) } else { $null }
  $memoryChanged = -not (($null -eq $memoryBefore -and $null -eq $memoryAfter) -or
    ($null -ne $memoryBefore -and $null -ne $memoryAfter -and [Convert]::ToBase64String($memoryBefore) -eq [Convert]::ToBase64String($memoryAfter)))
  if ($memoryChanged) {
    if ($null -eq $memoryBefore) { Remove-Item -LiteralPath $memory -Force } else { [IO.File]::WriteAllBytes($memory, $memoryBefore) }
  }
  $summary = [ordered]@{
    result = $result; failure = $failure; invoices = $count; keystrokes = $script:keys; exe = $Exe; supplierMemoryChanged = $memoryChanged
    maximized = [bool]$Maximize; os = [Environment]::OSVersion.VersionString; arch = $env:PROCESSOR_ARCHITECTURE; ranAt = (Get-Date).ToString('o'); steps = $log
  }
  $summary | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 (Join-Path $Out 'keyboard-only.json')
  if ($result -eq 'passed') {
    Remove-Item -LiteralPath $journal -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $sandbox -Recurse -Force -ErrorAction SilentlyContinue
  } else {
    Write-Host "Kept for inspection: $sandbox and $journal"
  }
}
if ($result -ne 'passed') { exit 1 }
