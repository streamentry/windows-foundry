<#
Release checklist item 2.3 (docs/releases/file-organizer.md): the category Move (Scan, then Move) on a full volume.

Makes a 64 MB NTFS volume (FullVolume.psm1) and writes synthetic files named for the app's three categories (Images,
Documents and Archives) into an inbox on it. Then it fills the volume until it refuses a 64 KB write, and drives the app's
window in two launches:
  1. Full volume. Scan must list every file as eligible with no conflicts. Move must finish: every file must be at exactly
     one of its two paths (the inbox root, or its category folder) with its original SHA-256, each file must have its own
     journal entry, and the results list must show one row per file (a moved file names its category, a held file gives a
     reason). The status line must count the same files as the disk. If anything moved, Undo batches must offer the same
     number and leave every file at exactly one path.
  2. The filler is deleted, so space returns. Undo batches until every file is back at the inbox root. Scan and Move: every
     file must move. Undo batches until every file is back at its original path with its original SHA-256, and no batch in
     the journal is left unfinished.
Positive control, first: while the volume is full it must refuse a 64 KB write. If it accepts one, the run fails instead of
reporting that the app handled a full disk.

Limits (state them with any result): one fixed 64 MB NTFS volume made from a virtual disk, filled with zeros; synthetic
binary files; the results rows and the status line are read in English (the run is en-US). A standard user, a real OneDrive
folder and ARM64 are not covered.

Needs an elevated session, because it attaches a virtual disk and assigns it a drive letter. The exe is the app of an
installed MSIX package when -AppUserModelId is given (tools/msix-smoke.ps1 passes it), or the published exe otherwise.

Usage: powershell -File category-move-full.ps1 -Exe <FileOrganizer.App.exe> [-AppUserModelId <PackageFamilyName>!App] [-PerCategory 4] [-Out <folder>]
Exit code 0 means every check passed; the summary is written to <Out>\category-move-full.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$AppUserModelId = '',
  [ValidateRange(1, 10)][int]$PerCategory = 4,
  [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'category-move-full-ui')
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'InvoiceJournal.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'FullVolume.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

$tag = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$sha = [Security.Cryptography.SHA256]::Create()
function Get-Hash([string]$path) { [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($path))) }

$log = [Collections.Generic.List[object]]::new()
$facts = [ordered]@{}
function Write-Step([string]$step, $data = @{}) {
  $entry = [ordered]@{ step = $step; at = (Get-Date).ToString('o') }
  foreach ($k in $data.Keys) { $entry[$k] = $data[$k] }
  $log.Add($entry)
  Write-Host ("{0}: {1}" -f $step, (($data.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ', '))
}

# Synthetic files: one stem per category that the app files by extension (Organizer.Categories in FileOrganizer.Core).
# The names are long, about 125 characters, as scanned invoices often are. A long name makes each entry of the category
# folder's index large, so the folder fits only a few entries in its file record; the next entry needs a new cluster, and
# a full volume refuses that. This is the case the drive is for (short names all moved on a full volume in the first run).
$longPart = '-Musterlieferant-Gesellschaft-mit-beschraenkter-Haftung-Rechnung-vom-2026-11-Zahlungsziel-30-Tage-Scan-final-v2'
$kinds = @(
  @{ Stem = 'photo'; Extension = '.jpg'; Category = 'Images' },
  @{ Stem = 'statement'; Extension = '.txt'; Category = 'Documents' },
  @{ Stem = 'backup'; Extension = '.zip'; Category = 'Archives' }
)
$files = [Collections.Generic.List[object]]::new()
foreach ($kind in $kinds) {
  for ($n = 1; $n -le $PerCategory; $n++) {
    $name = '{0}-{1:D2}{2}{3}' -f $kind.Stem, $n, $longPart, $kind.Extension
    $files.Add([pscustomobject]@{ Name = $name; Category = $kind.Category; Seed = $files.Count + 1; Hash = $null })
  }
}

$result = 'failed'
$failure = $null
$app = $null
$vhd = Join-Path $env:USERPROFILE "category-move-full-$tag.vhd"
$vhdCreated = $false
$letter = $null
$inbox = $null
$sandbox = $null
$filler = $null
$journalName = $null
$journalRoots = @(Get-InvoiceJournalRoots -AppUserModelId $AppUserModelId)

function Get-JournalFolder { Find-InvoiceJournal -Roots $journalRoots -Name $journalName }

function Get-BatchFolders {
  <# The journal's batch folders for this inbox, oldest first. Empty before the first move. #>
  $journal = Get-JournalFolder
  if (-not $journal) { return @() }
  @(Get-ChildItem -LiteralPath $journal -Directory | Sort-Object Name)
}

function Wait-NewFinishedBatch($app, [string[]]$before) {
  <# The batch the app wrote for the move that just ran: a journal folder that did not exist before, with its finished marker. #>
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while ($true) {
    $fresh = @(Get-BatchFolders | Where-Object { $before -notcontains $_.Name })
    $done = @($fresh | Where-Object { [IO.File]::Exists((Join-Path $_.FullName 'finished')) })
    if ($done.Count -gt 1) { throw "More than one new batch finished: $($done.Name -join ', ')" }
    if ($done.Count -eq 1) { return $done[0] }
    if ($clock.ElapsedMilliseconds -gt 120000) { throw "No finished batch within 120 s; status: $(Get-FoundryValue $app 'Status')" }
    Start-Sleep -Milliseconds 100
  }
}

function Get-Placement([string]$when) {
  <# Each file at exactly one of its two paths with its original SHA-256: 'root' (the inbox root) or 'category'. Throws when a
     file is at neither or both paths, or when the inbox holds any other file. #>
  $places = [ordered]@{}
  $known = @{}
  foreach ($file in $files) {
    $atRoot = Join-Path $inbox $file.Name
    $atCategory = Join-Path (Join-Path $inbox $file.Category) $file.Name
    $known[$atRoot] = $true
    $known[$atCategory] = $true
    $inRoot = [IO.File]::Exists($atRoot)
    $inCategory = [IO.File]::Exists($atCategory)
    if ($inRoot -and $inCategory) { throw "${when}: $($file.Name) is at both of its paths" }
    if (-not $inRoot -and -not $inCategory) { throw "${when}: $($file.Name) is at neither of its paths" }
    $where = if ($inRoot) { $atRoot } else { $atCategory }
    if ((Get-Hash $where) -ne $file.Hash) { throw "${when}: $($file.Name) changed content" }
    $places[$file.Name] = if ($inRoot) { 'root' } else { 'category' }
  }
  $extra = @(Get-ChildItem -LiteralPath $inbox -Recurse -Force -File | Where-Object { -not $known.ContainsKey($_.FullName) })
  if ($extra.Count) { throw "${when}: unexpected files in the inbox: $($extra.FullName -join ', ')" }
  $places
}

function Count-Place($places, [string]$place) { @($places.Values | Where-Object { $_ -eq $place }).Count }

function Get-CategoryFolders {
  <# The category folders in the inbox, with the number of files each holds. #>
  @(Get-ChildItem -LiteralPath $inbox -Directory | ForEach-Object {
    [ordered]@{ name = $_.Name; files = @(Get-ChildItem -LiteralPath $_.FullName -File).Count }
  })
}

function Open-Inbox {
  $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  Maximize-FoundryWindow $app
  Set-FoundryValue $app 'Folder' $inbox
  $app
}

function Confirm-Dialog($app) { Invoke-FoundryButton $app 'PrimaryButton' }

function Get-StatusCounts($app, [string]$pattern, [string]$what) {
  <# The two numbers of a status line, in the order the en-US text gives them. #>
  $text = Get-FoundryValue $app 'Status'
  if ($text -match $pattern) {
    return [pscustomobject]@{ First = [int]($matches[1] -replace '\D', ''); Second = [int]($matches[2] -replace '\D', ''); Status = $text }
  }
  throw "The status line has no $what counts: $text"
}

function Get-ResultRows($app) {
  <# The text of each row in the results list: one Text element per row. #>
  $results = Find-FoundryElement $app 'Results'
  $text = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Text)
  @($results.FindAll([Windows.Automation.TreeScope]::Descendants, $text) | ForEach-Object { [string]$_.Current.Name })
}

function Assert-ResultRows($app, $places, [string]$when) {
  <# One result row per file. A file at its category folder has a row that names the category; a held file has a row
     that gives a reason after its name. #>
  $rows = @(Get-ResultRows $app)
  foreach ($file in $files) {
    $named = @($rows | Where-Object { $_.StartsWith($file.Name + ' ', [StringComparison]::Ordinal) })
    if ($named.Count -ne 1) { throw "${when}: $($named.Count) result rows name $($file.Name), expected one" }
    $row = $named[0]
    if ($places[$file.Name] -eq 'category') {
      if (-not $row.Contains($file.Category)) { throw "${when}: the row for $($file.Name) does not name its category: $row" }
    } elseif ($row.Substring($file.Name.Length) -notmatch ':\s*\S') {
      throw "${when}: the row for held $($file.Name) gives no reason: $row"
    }
  }
}

function Scan-Inbox($app) {
  Invoke-FoundryButton $app 'Scan'
  Wait-FoundryEnabled $app 'Move'
  Get-StatusCounts $app '(\d[\d,]*) eligible; (\d[\d,]*) conflicts' 'preview'
}

function Move-Inbox($app) {
  <# Move, then confirm. Scan is disabled while the move runs and enabled again only after the results list and the status
     line are updated, so waiting for it ends the wait at the right time. #>
  $before = @(Get-BatchFolders | ForEach-Object { $_.Name })
  Invoke-FoundryButton $app 'Move'
  Confirm-Dialog $app
  $batch = Wait-NewFinishedBatch $app $before
  Wait-FoundryEnabled $app 'Scan'
  [pscustomobject]@{ Batch = $batch; Status = (Get-FoundryValue $app 'Status') }
}

function Undo-Batch($app, [int]$expectRecoverable) {
  <# Undo batches, confirmed. Recovery must offer the number of files that are still at a category folder. #>
  Invoke-FoundryButton $app 'Recovery'
  Find-FoundryElement $app 'PrimaryButton' | Out-Null
  $offered = Get-StatusCounts $app '(\d[\d,]*) recoverable; (\d[\d,]*) need' 'recovery'
  if ($offered.First -ne $expectRecoverable) { throw "Undo batches offers $($offered.First) recoverable files; expected $expectRecoverable. Status: $($offered.Status)" }
  Confirm-Dialog $app
  Wait-FoundryEnabled $app 'Recovery'
  Get-FoundryValue $app 'Status'
}

function Undo-UntilOriginal($app, [string]$when) {
  <# Undoes batches until every file is back at the inbox root. At most four undos, then the run fails. #>
  for ($round = 1; $round -le 4; $round++) {
    $places = Get-Placement "${when}, before undo $round"
    $filed = Count-Place $places 'category'
    if ($filed -eq 0) { return }
    $status = Undo-Batch $app $filed
    Write-Step 'undo' @{ when = $when; round = $round; status = $status }
  }
  $places = Get-Placement "${when}, after four undos"
  if ((Count-Place $places 'category') -ne 0) { throw "${when}: files are still in their category folders after four undos" }
}

try {
  $principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
  if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'This drive attaches a virtual disk and assigns it a drive letter, so it must run in an elevated (administrator) PowerShell.'
  }

  # 0. A 64 MB NTFS volume on a free drive letter, made from a virtual disk (FullVolume.psm1).
  $vhdCreated = $true
  $letter = New-FullTestVolume -ImagePath $vhd -Label "CATEGORY$tag"
  $drive = New-Object -TypeName IO.DriveInfo -ArgumentList "$letter`:\"
  if ($drive.DriveType -ne [IO.DriveType]::Fixed -or $drive.DriveFormat -ne 'NTFS') {
    throw "The test volume is $($drive.DriveType) $($drive.DriveFormat), not a fixed NTFS volume"
  }
  $facts.volume = [ordered]@{ drive = "$letter`:"; type = [string]$drive.DriveType; format = $drive.DriveFormat; totalBytes = $drive.TotalSize }
  Write-Step 'volume-ready' @{ drive = "$letter`:"; totalBytes = $drive.TotalSize }

  # Not under %TEMP% or %LOCALAPPDATA%: writes there by an MSIX-installed app are redirected into its package.
  $sandbox = "$letter`:\category-move-full-$tag"
  New-Item -ItemType Directory -Force -Path $sandbox | Out-Null
  $inbox = (New-Item -ItemType Directory -Force -Path (Join-Path $sandbox 'inbox')).FullName
  $filler = Join-Path $sandbox 'filler.bin'
  $journalName = Get-InvoiceJournalName -Inbox $inbox
  if (Get-JournalFolder) { throw 'A journal already exists for the temporary inbox' }

  foreach ($file in $files) {
    $bytes = New-Object byte[] 3072
    ([Random]::new($file.Seed)).NextBytes($bytes)
    $path = Join-Path $inbox $file.Name
    [IO.File]::WriteAllBytes($path, $bytes)
    $file.Hash = Get-Hash $path
  }
  $facts.filesWritten = $files.Count

  # 1. Fill the volume, then check that it refuses a write (the positive control for everything below).
  $facts.freeBytesBeforeFill = $drive.AvailableFreeSpace
  Write-FullTestFiller -Filler $filler
  $refused = Get-FullTestRefusedWrite -Folder $sandbox
  if (-not $refused) { throw 'The volume still accepts a 64 KB write after the fill, so the run cannot show disk-full behaviour.' }
  $facts.refusedWriteHResult = $refused
  $facts.freeBytesAfterFill = $drive.AvailableFreeSpace
  Write-Step 'volume-full' @{ refusedWrite = $refused; freeBytes = $facts.freeBytesAfterFill }

  # 2. Launch 1, on the full volume: Scan, Move, then Undo batches if anything moved.
  $app = Open-Inbox
  Write-Step 'launched' @{ startupMs = $app.StartupMs; volume = 'full' }
  $preview = Scan-Inbox $app
  if ($preview.First -ne $files.Count -or $preview.Second -ne 0) {
    throw "Preview on the full volume shows $($preview.First) eligible and $($preview.Second) conflicts; expected $($files.Count) and 0. Status: $($preview.Status)"
  }
  $facts.previewStatusFullVolume = $preview.Status
  $move = Move-Inbox $app
  $intents = @(Get-ChildItem -LiteralPath $move.Batch.FullName -Filter '*.json').Count
  if ($intents -ne $files.Count) { throw "The batch journaled $intents files; expected $($files.Count)" }
  $places = Get-Placement 'after Move on the full volume'
  $moved = Count-Place $places 'category'
  $held = Count-Place $places 'root'
  $counts = Get-StatusCounts $app '(\d[\d,]*) moved; (\d[\d,]*) skipped' 'move'
  if ($counts.First -ne $moved -or $counts.Second -ne $held) {
    throw "The status line says $($counts.First) moved and $($counts.Second) skipped; the disk shows $moved and $held. Status: $($counts.Status)"
  }
  Assert-ResultRows $app $places 'after Move on the full volume'
  $rows = @(Get-ResultRows $app)
  $facts.resultRowsFullVolume = $rows
  Write-Step 'result-rows-full-volume' @{ rows = ($rows -join ' | ') }
  $facts.intentsOnFullVolume = $intents
  $facts.movedOnFullVolume = $moved
  $facts.heldOnFullVolume = $held
  $facts.moveStatusFullVolume = $move.Status
  $facts.categoryFoldersAfterMoveOnFullVolume = Get-CategoryFolders
  Write-Step 'moved-on-full-volume' @{ moved = $moved; held = $held; status = $move.Status }

  if ($moved -gt 0) {
    $undoStatus = Undo-Batch $app $moved
    $places = Get-Placement 'after Undo batches on the full volume'
    $facts.undoStatusFullVolume = $undoStatus
    $facts.restoredOnFullVolume = Count-Place $places 'root'
    $facts.stillFiledAfterUndoOnFullVolume = Count-Place $places 'category'
    Write-Step 'undo-on-full-volume' @{ restored = $facts.restoredOnFullVolume; stillFiled = $facts.stillFiledAfterUndoOnFullVolume }
  }
  $facts.categoryFoldersAfterUndoOnFullVolume = Get-CategoryFolders
  Close-FoundryApp $app
  $app = $null

  # 3. Space returns: delete the filler, undo whatever is still filed, then Scan and Move: every file must move.
  Remove-Item -LiteralPath $filler -Force
  $facts.freeBytesAfterFree = (New-Object -TypeName IO.DriveInfo -ArgumentList "$letter`:\").AvailableFreeSpace
  if ($facts.freeBytesAfterFree -lt 16MB) { throw "Only $($facts.freeBytesAfterFree) bytes are free after the filler was deleted" }
  Write-Step 'space-freed' @{ freeBytes = $facts.freeBytesAfterFree }

  $app = Open-Inbox
  Write-Step 'launched' @{ startupMs = $app.StartupMs; volume = 'free' }
  Undo-UntilOriginal $app 'before the move with space'
  $preview = Scan-Inbox $app
  if ($preview.First -ne $files.Count -or $preview.Second -ne 0) {
    throw "Preview with space shows $($preview.First) eligible and $($preview.Second) conflicts; expected $($files.Count) and 0. Status: $($preview.Status)"
  }
  $move = Move-Inbox $app
  $places = Get-Placement 'after Move with space'
  $movedWithSpace = Count-Place $places 'category'
  if ($movedWithSpace -ne $files.Count) { throw "Only $movedWithSpace of $($files.Count) files moved with space available. Status: $($move.Status)" }
  Assert-ResultRows $app $places 'after Move with space'
  $facts.moveStatusWithSpace = $move.Status
  Write-Step 'moved-with-space' @{ moved = $movedWithSpace; status = $move.Status }

  # 4. Undo everything: every file back at the inbox root with its original SHA-256, and no batch left unfinished.
  Undo-UntilOriginal $app 'final undo'
  $places = Get-Placement 'after the final undo'
  if ((Count-Place $places 'root') -ne $files.Count) { throw 'Not every file is back at the inbox root' }
  Write-Step 'verified' @{ files = $files.Count }
  Close-FoundryApp $app
  $app = $null
  $unfinished = @(Get-BatchFolders | Where-Object { -not [IO.File]::Exists((Join-Path $_.FullName 'finished')) })
  if ($unfinished.Count) { throw "Unfinished batches are left in the journal: $($unfinished.Name -join ', ')" }
  $facts.batchesInJournal = @(Get-BatchFolders).Count
  $facts.categoryFoldersAfterFinalUndo = Get-CategoryFolders
  $result = 'passed'
} catch {
  $failure = $_.Exception.Message
  Write-Host "FAILED: $failure"
} finally {
  if ($app) { Stop-FoundryApp $app }
  if ($result -ne 'passed' -and $inbox -and (Test-Path -LiteralPath $inbox)) {
    $facts.inboxAtEnd = @(Get-ChildItem -LiteralPath $inbox -Recurse -Force -File | ForEach-Object {
      '{0} ({1} bytes)' -f $_.FullName.Substring($inbox.Length + 1), $_.Length })
  }
  if ($journalName) { $facts.journalFound = Get-JournalFolder }
  if ($vhdCreated) { Remove-FullTestVolume -ImagePath $vhd }
  $summary = [ordered]@{
    result = $result; failure = $failure; exe = $Exe; appUserModelId = $AppUserModelId; files = $files.Count
    facts = $facts; os = [Environment]::OSVersion.VersionString; arch = $env:PROCESSOR_ARCHITECTURE
    ranAt = (Get-Date).ToString('o'); steps = $log
  }
  $summary | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 (Join-Path $Out 'category-move-full.json')
  if ($result -eq 'passed' -and $journalName) {
    foreach ($root in $journalRoots) { Remove-Item -LiteralPath (Join-Path $root $journalName) -Recurse -Force -ErrorAction SilentlyContinue }
  }
}
if ($result -ne 'passed') { exit 1 }
