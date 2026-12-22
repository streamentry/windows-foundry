<#
Release checklist item 2.2 (docs/releases/file-organizer.md): kill the real app while its window files invoices.

Invoice filing renames each confirmed invoice to Filed\YYYY-MM\"YYYY-MM-DD Supplier InvoiceID.ext" through the same
write-ahead move journal as a plain move. kill-mid-batch.ps1 covers the plain move; this script covers the filing path,
where source and destination names differ and the destination is in a new month folder.

Drives the Invoice Inbox exe through UI Automation on a synthetic inbox of plain-text invoices. The exe is the published
build, or the app of an installed MSIX package when -AppUserModelId is given (tools/msix-smoke.ps1 passes it):
  1. Invoices; confirm every invoice as pre-filled; File invoices; kill the process (TerminateProcess) part-way.
  2. Relaunch; Undo batches must report exactly the filed invoices recoverable and none to review.
     Start the undo and kill the process part-way through it.
  3. Relaunch; Undo batches must offer exactly the invoices still filed; finish the undo.
  4. Read, confirm and file every invoice again; Undo batches must offer all of them and restore every one.
After every step each invoice must be at exactly one of its two paths (original name, or its filed name) with its
original SHA-256, and no other file may appear in the inbox.

Language-neutral: it waits on buttons, dialogs and the file system, and reads only the numbers in the status line.
The app keeps its journal in %LOCALAPPDATA%\WindowsFoundry\file-organizer\move-journal, one folder per inbox; an installed
MSIX app may keep it in its package's LocalCache instead (InvoiceJournal.psm1 looks in both places).
Confirming an invoice can add its supplier to supplier-memory.tsv beside that folder when the document carries sender
keys; these fixtures carry none. The script still restores that file in each place if a run changed it, and records whether it did.
The script removes only the journal folder of its own temporary inbox, and only after a pass.
Each launch is maximized first: on GitHub's runner a new window is 754 px wide, where Move and Undo batches sit in the
command bar's overflow menu, and the drive does not open that menu.

Usage: powershell -File kill-mid-filing.ps1 -Exe <FileOrganizer.App.exe> [-AppUserModelId <PackageFamilyName>!App] [-Invoices 250] [-Out <folder>]
Exit code 0 means every check passed; the summary is written to <Out>\kill-mid-filing.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$AppUserModelId = '',
  # InvoiceReconciliation.MaxFiles: the app reads at most 300 documents per invoice batch.
  [ValidateRange(10, 300)][int]$Invoices = 250,
  [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'invoice-kill-filing-ui')
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'InvoiceJournal.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

# Not under %TEMP% or %LOCALAPPDATA%: writes there by an MSIX-installed app are redirected into its package.
$sandbox = Join-Path $env:USERPROFILE ('invoice-kill-filing-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$inbox = Join-Path $sandbox 'inbox'
New-Item -ItemType Directory -Force -Path $inbox | Out-Null
$inbox = (Get-Item $inbox).FullName
$month = Join-Path $inbox 'Filed\2026-11'
$sha = [Security.Cryptography.SHA256]::Create()
function Get-Hash([string]$path) { [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($path))) }

# Every field labeled, so each invoice can be confirmed as pre-filled. One supplier and month; the ID keeps names unique.
$expected = @{}   # original name -> @{ Hash; Filed }
for ($i = 1; $i -le $Invoices; $i++) {
  $name = 'invoice-{0:D5}.txt' -f $i
  $day = '2026-11-{0:D2}' -f (($i % 28) + 1)
  $id = 'KC-{0:D5}' -f $i
  $path = Join-Path $inbox $name
  [IO.File]::WriteAllText($path, "Supplier: Kill Check Supplier`nInvoice ID: $id`nDate: $day`nCurrency: EUR`nTotal: $($i * 3).50`n")
  $expected[$name] = @{ Hash = (Get-Hash $path); Filed = (Join-Path $month "$day Kill Check Supplier $id.txt") }
}

$journalRoots = @(Get-InvoiceJournalRoots -AppUserModelId $AppUserModelId)
$journalName = Get-InvoiceJournalName -Inbox $inbox
function Get-Journal { Find-InvoiceJournal -Roots $journalRoots -Name $journalName }
# The supplier memory file sits beside the move-journal folder, in each place the app may write.
$memories = @($journalRoots | ForEach-Object { Join-Path (Split-Path -Parent $_) 'supplier-memory.tsv' })
$memoryBefore = @{}
foreach ($memory in $memories) { $memoryBefore[$memory] = if ([IO.File]::Exists($memory)) { [IO.File]::ReadAllBytes($memory) } else { $null } }

$log = [Collections.Generic.List[object]]::new()
function Write-Step([string]$step, $data) {
  $entry = [ordered]@{ step = $step; at = (Get-Date).ToString('o') }
  foreach ($k in $data.Keys) { $entry[$k] = $data[$k] }
  $log.Add($entry)
  Write-Host ("{0}: {1}" -f $step, (($data.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ', '))
}

function Get-Placement {
  <# Every invoice at exactly one of its two paths, with its original content. Returns @{ Original; Filed }. #>
  $original = 0; $filedCount = 0
  foreach ($name in $expected.Keys) {
    $a = Join-Path $inbox $name; $b = $expected[$name].Filed
    $atA = [IO.File]::Exists($a); $atB = [IO.File]::Exists($b)
    if ($atA -eq $atB) { throw "$name is at $(if ($atA) { 'both paths' } else { 'neither path' })" }
    $path = if ($atA) { $a } else { $b }
    if ((Get-Hash $path) -ne $expected[$name].Hash) { throw "$name changed content at $path" }
    if ($atA) { $original++ } else { $filedCount++ }
  }
  $known = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
  foreach ($name in $expected.Keys) { [void]$known.Add((Join-Path $inbox $name)); [void]$known.Add($expected[$name].Filed) }
  $extra = @(Get-ChildItem -LiteralPath $inbox -Recurse -File | Where-Object { -not $known.Contains($_.FullName) })
  if ($extra.Count) { throw "Unexpected files in the inbox: $($extra.FullName -join ', ')" }
  @{ Original = $original; Filed = $filedCount }
}

function Get-FiledCount { if ([IO.Directory]::Exists($month)) { @([IO.Directory]::EnumerateFiles($month)).Count } else { 0 } }

function Open-Inbox {
  $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  Maximize-FoundryWindow $app
  Set-FoundryValue $app 'Folder' $inbox
  $app
}

function Wait-Enabled($app, [string]$id, [int]$timeoutMs = 120000) {
  $e = Find-FoundryElement $app $id
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not $e.Current.IsEnabled) {
    if ($clock.ElapsedMilliseconds -gt $timeoutMs) { throw "$id stayed disabled for $timeoutMs ms" }
    Start-Sleep -Milliseconds 20
  }
}

function Confirm-Dialog($app) { Invoke-FoundryButton $app 'PrimaryButton' }

function Get-StatusNumbers($app) {
  $text = Get-FoundryValue $app 'Status'
  @([regex]::Matches($text, '\d[\d,.\u00A0\u202F ]*') | ForEach-Object { [int]($_.Value -replace '\D', '') })
}

function Stop-Hard($app) {
  # TerminateProcess: no finally blocks, no flushes, as Task Manager's End task on a hung app.
  Stop-Process -Id $app.Process.Id -Force
  $app.Process.WaitForExit(10000) | Out-Null
}

function Wait-FiledCount([scriptblock]$until, [int]$timeoutMs = 120000) {
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not (& $until (Get-FiledCount))) {
    if ($clock.ElapsedMilliseconds -gt $timeoutMs) { throw "Timed out; $(Get-FiledCount) invoices filed" }
    Start-Sleep -Milliseconds 2
  }
}

function Open-Recovery($app) {
  Invoke-FoundryButton $app 'Recovery'
  Find-FoundryElement $app 'PrimaryButton' -TimeoutMs 30000 | Out-Null
  Get-StatusNumbers $app
}

function Confirm-AllInvoices($app) {
  <# Invoices, then accept every pre-filled invoice; returns once File invoices is enabled. #>
  Invoke-FoundryButton $app 'Invoices'
  # The confirm form appears only once every document has been read.
  try { Find-FoundryElement $app 'ConfirmButton' -TimeoutMs 120000 | Out-Null }
  catch { throw "No invoice to confirm: $($_.Exception.Message); status: $(Get-FoundryValue $app 'Status')" }
  Wait-Enabled $app 'Invoices'
  $clock = [Diagnostics.Stopwatch]::StartNew()
  for ($i = 0; $i -lt $Invoices; $i++) {
    try {
      Wait-Enabled $app 'ConfirmButton' 10000
      Invoke-FoundryButton $app 'ConfirmButton'
    } catch { throw "Confirming invoice $($i + 1) of ${Invoices}: $($_.Exception.Message); status: $(Get-FoundryValue $app 'Status')" }
  }
  Wait-Enabled $app 'FileInvoices'
  $clock.ElapsedMilliseconds
}

$result = 'failed'
$failure = $null
$app = $null
$memoryChanged = $false
try {
  if (Get-Journal) { throw 'A journal already exists for the temporary inbox' }

  # 1. File the invoices, killed part-way.
  $app = Open-Inbox
  $confirmMs = Confirm-AllInvoices $app
  Invoke-FoundryButton $app 'FileInvoices'
  Confirm-Dialog $app
  $clock = [Diagnostics.Stopwatch]::StartNew()
  $target = [int]($Invoices * 0.4)
  Wait-FiledCount { param($n) $n -ge $target }
  Stop-Hard $app
  $p = Get-Placement
  Write-Step 'filing-killed' @{ filed = $p.Filed; original = $p.Original; msAfterConfirm = $clock.ElapsedMilliseconds; confirmAllMs = $confirmMs }
  if ($p.Filed -eq 0 -or $p.Filed -eq $Invoices) { throw "Kill did not land inside the filing ($($p.Filed) of $Invoices filed); raise -Invoices" }
  $filedAtKill = $p.Filed

  # 2. Relaunch; the batch is interrupted with exactly the filed invoices recoverable. Undo, killed part-way.
  $app = Open-Inbox
  $numbers = Open-Recovery $app
  Write-Step 'recovery-after-filing-kill' @{ status = (Get-FoundryValue $app 'Status'); recoverable = $numbers[0]; review = $numbers[1] }
  if ($numbers[0] -ne $filedAtKill -or $numbers[1] -ne 0) { throw "Expected $filedAtKill recoverable and 0 to review; status numbers: $($numbers -join ', ')" }
  $journalFolder = Get-Journal
  if (-not $journalFolder) { throw 'The killed batch wrote no journal' }
  if ([IO.File]::Exists((Join-Path (Get-ChildItem $journalFolder -Directory | Select-Object -Last 1).FullName 'finished'))) { throw 'The killed batch is marked finished' }
  Confirm-Dialog $app
  $undoTarget = [int]($filedAtKill / 2)
  Wait-FiledCount { param($n) $n -le $undoTarget }
  Stop-Hard $app
  $p = Get-Placement
  Write-Step 'undo-killed' @{ filed = $p.Filed; original = $p.Original }
  if ($p.Filed -eq 0 -or $p.Filed -ge $filedAtKill) { throw "Kill did not land inside the undo ($($p.Filed) still filed)" }
  $filedAtUndoKill = $p.Filed

  # 3. Relaunch; finish the undo.
  $app = Open-Inbox
  $numbers = Open-Recovery $app
  Write-Step 'recovery-after-undo-kill' @{ status = (Get-FoundryValue $app 'Status'); recoverable = $numbers[0]; review = $numbers[1] }
  if ($numbers[0] -ne $filedAtUndoKill -or $numbers[1] -ne 0) { throw "Expected $filedAtUndoKill recoverable and 0 to review; status numbers: $($numbers -join ', ')" }
  Confirm-Dialog $app
  Wait-Enabled $app 'Recovery'
  Wait-FiledCount { param($n) $n -eq 0 }
  Stop-FoundryApp $app
  $p = Get-Placement
  Write-Step 'undo-finished' @{ filed = $p.Filed; original = $p.Original }
  if ($p.Original -ne $Invoices) { throw "$($p.Filed) invoices were not restored" }

  # 4. Read, confirm and file every invoice again; undo completely.
  $app = Open-Inbox
  Confirm-AllInvoices $app | Out-Null
  Invoke-FoundryButton $app 'FileInvoices'
  Confirm-Dialog $app
  Wait-FiledCount { param($n) $n -eq $Invoices }
  Wait-Enabled $app 'Recovery'
  $numbers = Open-Recovery $app
  Write-Step 'second-filing-done' @{ status = (Get-FoundryValue $app 'Status'); recoverable = $numbers[0]; review = $numbers[1] }
  if ($numbers[0] -ne $Invoices) { throw "Expected $Invoices recoverable after a complete filing" }
  Confirm-Dialog $app
  Wait-FiledCount { param($n) $n -eq 0 }
  Wait-Enabled $app 'Recovery'
  Stop-FoundryApp $app
  $p = Get-Placement
  Write-Step 'second-filing-undone' @{ filed = $p.Filed; original = $p.Original }
  if ($p.Original -ne $Invoices) { throw 'Second filing was not fully undone' }
  $unfinished = @(Get-ChildItem (Get-Journal) -Directory | Where-Object { -not (Test-Path (Join-Path $_.FullName 'finished')) })
  if ($unfinished.Count) { throw "Unfinished batches left in the journal: $($unfinished.Name -join ', ')" }
  $result = 'passed'
} catch {
  $failure = $_.Exception.Message
  Write-Host "FAILED: $failure"
} finally {
  if ($app -and -not $app.Process.HasExited) { Stop-Hard $app }
  foreach ($memory in $memories) {
    $before = $memoryBefore[$memory]
    $memoryAfter = if ([IO.File]::Exists($memory)) { [IO.File]::ReadAllBytes($memory) } else { $null }
    $same = (($null -eq $before) -and ($null -eq $memoryAfter)) -or
      (($null -ne $before) -and ($null -ne $memoryAfter) -and [Convert]::ToBase64String($before) -eq [Convert]::ToBase64String($memoryAfter))
    if (-not $same) {
      $memoryChanged = $true
      if ($null -eq $before) { Remove-Item -LiteralPath $memory -Force } else { [IO.File]::WriteAllBytes($memory, $before) }
    }
  }
  $summary = [ordered]@{
    result = $result; failure = $failure; invoices = $Invoices; exe = $Exe; appUserModelId = $AppUserModelId; supplierMemoryChanged = $memoryChanged; journal = (Get-Journal)
    os = [Environment]::OSVersion.VersionString; arch = $env:PROCESSOR_ARCHITECTURE; ranAt = (Get-Date).ToString('o'); steps = $log
  }
  $summary | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 (Join-Path $Out 'kill-mid-filing.json')
  if ($result -eq 'passed') {
    foreach ($root in $journalRoots) { Remove-Item -LiteralPath (Join-Path $root $journalName) -Recurse -Force -ErrorAction SilentlyContinue }
    Remove-Item -LiteralPath $sandbox -Recurse -Force -ErrorAction SilentlyContinue
  } else {
    Write-Host "Kept for inspection: $sandbox (journal folder $journalName)"
  }
}
if ($result -ne 'passed') { exit 1 }
