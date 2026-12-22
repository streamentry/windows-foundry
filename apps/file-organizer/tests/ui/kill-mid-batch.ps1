<#
Release checklist item 2.2 (docs/releases/file-organizer.md): kill the real app while its window runs a batch.

Drives the Invoice Inbox exe through UI Automation on a synthetic inbox of plain text files. The exe is the published
build, or the app of an installed MSIX package when -AppUserModelId is given (tools/msix-smoke.ps1 passes it):
  1. Preview and move; kill the process (TerminateProcess) part-way through the move.
  2. Relaunch; Undo batches must report the batch as interrupted with exactly the moved files recoverable.
     Start the undo and kill the process part-way through it.
  3. Relaunch; Undo batches again must finish the undo.
  4. A new batch must then be accepted and file every file; its undo must restore every file.
After every step each file must be at exactly one of its two paths with its original SHA-256.

Language-neutral: it waits on buttons, dialogs and the file system, and reads only the numbers in the status line.
The app keeps its journal in %LOCALAPPDATA%\WindowsFoundry\file-organizer\move-journal, one folder per inbox. An installed
MSIX app may keep it in its package's LocalCache instead; InvoiceJournal.psm1 looks in both places.
The script removes only the journal folder of its own temporary inbox, and only after the batch is finished.
Each launch is maximized first: on GitHub's runner a new window is 754 px wide, where Move and Undo batches sit in the
command bar's overflow menu, and the drive does not open that menu.

Usage: powershell -File kill-mid-batch.ps1 -Exe <FileOrganizer.App.exe> [-AppUserModelId <PackageFamilyName>!App] [-Files 1500] [-Out <folder>]
Exit code 0 means every check passed; the summary is written to <Out>\kill-mid-batch.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$AppUserModelId = '',
  [int]$Files = 1500,
  [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'invoice-kill-ui')
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'InvoiceJournal.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

# Not under %TEMP% or %LOCALAPPDATA%: writes there by an MSIX-installed app are redirected into its package.
$sandbox = Join-Path $env:USERPROFILE ('invoice-kill-ui-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$inbox = Join-Path $sandbox 'inbox'
$filed = Join-Path $inbox 'Documents'
New-Item -ItemType Directory -Force -Path $inbox | Out-Null
$inbox = (Get-Item $inbox).FullName
$sha = [Security.Cryptography.SHA256]::Create()
function Get-Hash([string]$path) { [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($path))) }

$expected = @{}
for ($i = 1; $i -le $Files; $i++) {
  $name = 'invoice-{0:D5}.txt' -f $i
  $path = Join-Path $inbox $name
  [IO.File]::WriteAllText($path, "Synthetic invoice $i`r`nSupplier: Test Supplier $($i % 37)`r`nTotal: $($i * 3).50 EUR`r`n$([Guid]::NewGuid())")
  $expected[$name] = Get-Hash $path
}

$journalRoots = @(Get-InvoiceJournalRoots -AppUserModelId $AppUserModelId)
$journalName = Get-InvoiceJournalName -Inbox $inbox
function Get-Journal { Find-InvoiceJournal -Roots $journalRoots -Name $journalName }

$log = [Collections.Generic.List[object]]::new()
function Write-Step([string]$step, $data) {
  $entry = [ordered]@{ step = $step; at = (Get-Date).ToString('o') }
  foreach ($k in $data.Keys) { $entry[$k] = $data[$k] }
  $log.Add($entry)
  Write-Host ("{0}: {1}" -f $step, (($data.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ', '))
}

function Get-Placement {
  <# Every file at exactly one of its two paths, with its original content. Returns @{ Original; Filed }. #>
  $original = 0; $moved = 0
  foreach ($name in $expected.Keys) {
    $a = Join-Path $inbox $name; $b = Join-Path $filed $name
    $atA = [IO.File]::Exists($a); $atB = [IO.File]::Exists($b)
    if ($atA -eq $atB) { throw "$name is at $(if ($atA) { 'both paths' } else { 'neither path' })" }
    $path = if ($atA) { $a } else { $b }
    if ((Get-Hash $path) -ne $expected[$name]) { throw "$name changed content at $path" }
    if ($atA) { $original++ } else { $moved++ }
  }
  $extra = @(Get-ChildItem -LiteralPath $inbox -Recurse -File | Where-Object { -not $expected.ContainsKey($_.Name) })
  if ($extra.Count) { throw "Unexpected files in the inbox: $($extra.FullName -join ', ')" }
  @{ Original = $original; Filed = $moved }
}

function Get-FiledCount { if ([IO.Directory]::Exists($filed)) { @([IO.Directory]::EnumerateFiles($filed)).Count } else { 0 } }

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
    Start-Sleep -Milliseconds 50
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
    if ($clock.ElapsedMilliseconds -gt $timeoutMs) { throw "Timed out; $(Get-FiledCount) files filed" }
    Start-Sleep -Milliseconds 5
  }
}

function Open-Recovery($app) {
  Invoke-FoundryButton $app 'Recovery'
  Find-FoundryElement $app 'PrimaryButton' -TimeoutMs 30000 | Out-Null
  Get-StatusNumbers $app
}

$result = 'failed'
$failure = $null
$app = $null
try {
  if (Get-Journal) { throw 'A journal already exists for the temporary inbox' }

  # 1. Move, killed part-way.
  $app = Open-Inbox
  Invoke-FoundryButton $app 'Scan'
  Wait-Enabled $app 'Move'
  Invoke-FoundryButton $app 'Move'
  Confirm-Dialog $app
  $clock = [Diagnostics.Stopwatch]::StartNew()
  $target = [int]($Files * 0.4)
  Wait-FiledCount { param($n) $n -ge $target }
  Stop-Hard $app
  $p = Get-Placement
  Write-Step 'move-killed' @{ filed = $p.Filed; original = $p.Original; msAfterConfirm = $clock.ElapsedMilliseconds }
  if ($p.Filed -eq 0 -or $p.Filed -eq $Files) { throw "Kill did not land inside the move ($($p.Filed) of $Files filed); raise -Files" }
  $movedAtKill = $p.Filed

  # 2. Relaunch; the batch is interrupted with exactly the moved files recoverable. Undo, killed part-way.
  $app = Open-Inbox
  $numbers = Open-Recovery $app
  Write-Step 'recovery-after-move-kill' @{ status = (Get-FoundryValue $app 'Status'); recoverable = $numbers[0]; review = $numbers[1] }
  if ($numbers[0] -ne $movedAtKill -or $numbers[1] -ne 0) { throw "Expected $movedAtKill recoverable and 0 to review; status numbers: $($numbers -join ', ')" }
  $journalFolder = Get-Journal
  if (-not $journalFolder) { throw 'The killed batch wrote no journal' }
  if ([IO.File]::Exists((Join-Path (Get-ChildItem $journalFolder -Directory | Select-Object -Last 1).FullName 'finished'))) { throw 'The killed batch is marked finished' }
  Confirm-Dialog $app
  $undoTarget = [int]($movedAtKill / 2)
  Wait-FiledCount { param($n) $n -le $undoTarget }
  Stop-Hard $app
  $p = Get-Placement
  Write-Step 'undo-killed' @{ filed = $p.Filed; original = $p.Original }
  if ($p.Filed -eq 0 -or $p.Filed -ge $movedAtKill) { throw "Kill did not land inside the undo ($($p.Filed) still filed)" }
  $filedAtUndoKill = $p.Filed

  # 3. Relaunch; finish the undo.
  $app = Open-Inbox
  $numbers = Open-Recovery $app
  Write-Step 'recovery-after-undo-kill' @{ status = (Get-FoundryValue $app 'Status'); recoverable = $numbers[0]; review = $numbers[1] }
  if ($numbers[0] -ne $filedAtUndoKill -or $numbers[1] -ne 0) { throw "Expected $filedAtUndoKill recoverable and 0 to review; status numbers: $($numbers -join ', ')" }
  Confirm-Dialog $app
  Wait-Enabled $app 'Recovery'
  Wait-FiledCount { param($n) $n -eq 0 }
  $numbers = Get-StatusNumbers $app
  Stop-FoundryApp $app
  $p = Get-Placement
  Write-Step 'undo-finished' @{ filed = $p.Filed; original = $p.Original; recoverable = $numbers[0]; review = $numbers[1] }
  if ($p.Original -ne $Files) { throw "$($p.Filed) files were not restored" }

  # 4. A new batch is accepted, files everything, and undoes completely.
  $app = Open-Inbox
  Invoke-FoundryButton $app 'Scan'
  Wait-Enabled $app 'Move'
  Invoke-FoundryButton $app 'Move'
  Confirm-Dialog $app
  Wait-FiledCount { param($n) $n -eq $Files }
  Wait-Enabled $app 'Recovery'
  $numbers = Open-Recovery $app
  Write-Step 'second-batch-filed' @{ status = (Get-FoundryValue $app 'Status'); recoverable = $numbers[0]; review = $numbers[1] }
  if ($numbers[0] -ne $Files) { throw "Expected $Files recoverable after a complete batch" }
  Confirm-Dialog $app
  Wait-FiledCount { param($n) $n -eq 0 }
  Wait-Enabled $app 'Recovery'
  Stop-FoundryApp $app
  $p = Get-Placement
  Write-Step 'second-batch-undone' @{ filed = $p.Filed; original = $p.Original }
  if ($p.Original -ne $Files) { throw 'Second batch was not fully undone' }
  $unfinished = @(Get-ChildItem (Get-Journal) -Directory | Where-Object { -not (Test-Path (Join-Path $_.FullName 'finished')) })
  if ($unfinished.Count) { throw "Unfinished batches left in the journal: $($unfinished.Name -join ', ')" }
  $result = 'passed'
} catch {
  $failure = $_.Exception.Message
  Write-Host "FAILED: $failure"
} finally {
  if ($app -and -not $app.Process.HasExited) { Stop-Hard $app }
  $summary = [ordered]@{
    result = $result; failure = $failure; files = $Files; exe = $Exe; appUserModelId = $AppUserModelId; journal = (Get-Journal)
    os = [Environment]::OSVersion.VersionString; arch = $env:PROCESSOR_ARCHITECTURE; ranAt = (Get-Date).ToString('o'); steps = $log
  }
  $summary | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 (Join-Path $Out 'kill-mid-batch.json')
  if ($result -eq 'passed') {
    foreach ($root in $journalRoots) { Remove-Item -LiteralPath (Join-Path $root $journalName) -Recurse -Force -ErrorAction SilentlyContinue }
    Remove-Item -LiteralPath $sandbox -Recurse -Force -ErrorAction SilentlyContinue
  } else {
    Write-Host "Kept for inspection: $sandbox (journal folder $journalName)"
  }
}
if ($result -ne 'passed') { exit 1 }
