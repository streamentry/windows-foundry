<#
Release checklist item 4 (docs/releases/file-organizer.md): the batch result states the Move flow shows in the real window,
read in English (FOUNDRY_UI_LANGUAGE=en-US, the QA language override, so the status line can be matched).

Each state is a fresh launch on its own synthetic inbox: scan it, then move it.
  finished  four plain text files, every file moves: the status reads "4 moved; 0 skipped".
  partial   invoice-2.txt is held open by another program (no sharing), so its move is skipped and the other three
            move: "3 moved; 1 skipped". Its result row says Skipped.
  failed    all four files are held open, so nothing moves: "0 moved; 4 skipped".
  error     the batch cannot start: a file sits where the inbox's journal folder has to be, so the move stops with the
            status "... Review the last batch before continuing." and nothing moves.
  running   one 8 GiB sparse text file (it reads as zeros and takes no disk space). The app reads the file twice before
            its rename, so the batch runs for several seconds. The window is captured while the status still reads
            "Recording recovery information and moving files...", with Move disabled. The status is read again after the
            capture: if it still reads that line, the batch was running when the image was taken.
Each state is saved as a window PNG (<Out>\<state>.png) and checked against the status counts, the result rows, the
placement (every file at exactly one of its two paths, with its original SHA-256) and, for the batches that started, the
journal: one batch, marked finished. An unfinished batch would open as "Interrupted batch" on the next launch, so a
skipped file must not leave one behind.

"Empty" is the first-launch capture that ui-capture.ps1 writes on every run.

Usage: pwsh -File batch-states.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>]
Exit code 0 means every state passed; the summary is written to <Out>\batch-states.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\batch-states' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-batch-states-ui' })
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Out = (Get-Item $Out).FullName
$Exe = (Resolve-Path $Exe).Path

$sandbox = Join-Path ([IO.Path]::GetTempPath()) ('invoice-states-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force -Path $sandbox | Out-Null
$sandbox = (Get-Item $sandbox).FullName
$journalRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'WindowsFoundry\file-organizer\move-journal'
$sha = [Security.Cryptography.SHA256]::Create()

# Streams the file through a 1 MiB buffer: the running state's file is 8 GiB, which ReadAllBytes cannot hold.
function Get-Hash([string]$path) {
  $stream = [IO.FileStream]::new($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read, 1MB)
  try { [BitConverter]::ToString($sha.ComputeHash($stream)) } finally { $stream.Dispose() }
}

# The app keeps one journal folder per inbox: the SHA-256 of the upper-cased inbox path (MoveJournal.Store).
function Get-JournalStore([string]$root) {
  Join-Path $journalRoot ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($root.ToUpperInvariant()))).Replace('-', ''))
}

# A sparse file of 8 GiB: no disk space is used and it reads as zeros. The app reads it twice before the rename
# (MoveJournal.Prepare and Matches), so the batch stays busy for several seconds.
function New-LargeFile([string]$path) {
  [IO.File]::WriteAllBytes($path, [byte[]]@())
  fsutil.exe sparse setflag $path | Out-Null
  if ($LASTEXITCODE -ne 0) { throw "fsutil could not mark $path as sparse" }
  $stream = [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite)
  try { $stream.SetLength(8GB) } finally { $stream.Dispose() }
  if ((Get-Item -LiteralPath $path).Length -ne 8GB) { throw "$path is not 8 GiB long" }
}

function New-Inbox([string]$name, [switch]$Large) {
  $root = Join-Path $sandbox $name
  New-Item -ItemType Directory -Force -Path $root | Out-Null
  $root = (Get-Item $root).FullName
  $expected = [ordered]@{}
  if ($Large) {
    $path = Join-Path $root 'invoice-large.txt'
    New-LargeFile $path
    $expected['invoice-large.txt'] = Get-Hash $path
  } else {
    foreach ($i in 1..4) {
      $file = "invoice-$i.txt"
      $path = Join-Path $root $file
      [IO.File]::WriteAllText($path, "Synthetic invoice $i`r`nSupplier: Test Supplier $i`r`nTotal: ${i}.50 EUR`r`n$([Guid]::NewGuid())")
      $expected[$file] = Get-Hash $path
    }
  }
  [pscustomobject]@{ Root = $root; Filed = (Join-Path $root 'Documents'); Expected = $expected }
}

# A file held open with no sharing: the app's own read of it fails, so the app skips that file's move.
function Hold-File([string]$path) {
  [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::None)
}

function Wait-Enabled($app, [string]$id) {
  $element = Find-FoundryElement $app $id
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not $element.Current.IsEnabled) {
    if ($clock.ElapsedMilliseconds -gt 30000) { throw "$id stayed disabled for 30 s" }
    Start-Sleep -Milliseconds 50
  }
}

function Get-Counts($app) {
  $text = Get-FoundryValue $app 'Status'
  if ($text -notmatch '(\d+) moved; (\d+) skipped') { throw "The status line has no moved and skipped counts: $text" }
  [ordered]@{ moved = [int]$matches[1]; skipped = [int]$matches[2]; status = $text }
}

# The result rows are the Text elements of the results list: one TextBlock per row.
function Get-ResultRows($app) {
  $results = Find-FoundryElement $app 'Results'
  $text = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Text)
  @($results.FindAll([Windows.Automation.TreeScope]::Descendants, $text) | ForEach-Object { [string]$_.Current.Name })
}

function Get-Placement($box) {
  $original = 0; $filed = 0
  foreach ($name in $box.Expected.Keys) {
    $a = Join-Path $box.Root $name; $b = Join-Path $box.Filed $name
    $atA = [IO.File]::Exists($a); $atB = [IO.File]::Exists($b)
    if ($atA -eq $atB) { throw "$name is at $(if ($atA) { 'both of its paths' } else { 'neither of its paths' })" }
    $path = if ($atA) { $a } else { $b }
    if ((Get-Hash $path) -ne $box.Expected[$name]) { throw "$name changed content at $path" }
    if ($atA) { $original++ } else { $filed++ }
  }
  $extra = @(Get-ChildItem -LiteralPath $box.Root -Recurse -File | Where-Object { -not $box.Expected.Contains($_.Name) })
  if ($extra.Count) { throw "Unexpected files in the inbox: $($extra.FullName -join ', ')" }
  [ordered]@{ original = $original; filed = $filed }
}

function Get-JournalBatches([string]$store) {
  $batches = @(Get-ChildItem -LiteralPath $store -Directory -ErrorAction SilentlyContinue)
  [ordered]@{ batches = $batches.Count; unfinished = @($batches | Where-Object { -not (Test-Path -LiteralPath (Join-Path $_.FullName 'finished')) }).Count }
}

# The batch's status line reads "Recording recovery information and moving files..." until the batch ends. This waits for
# that line, then captures the window while the batch runs. Move must be disabled then. The status is read again after
# the capture: if it still reads that line, the batch was running when the image was taken.
function Get-RunningCapture($app, [string]$path) {
  $during = Wait-FoundryText $app 'Status' 'Recording recovery information' -TimeoutMs 20000
  $moveEnabled = [bool](Find-FoundryElement $app 'Move').Current.IsEnabled
  $image = Save-FoundryWindowImage $app $path
  $after = Get-FoundryValue $app 'Status'
  [ordered]@{
    Image = $image; StatusDuring = $during; MoveEnabled = $moveEnabled; StatusAfter = $after
    StillRunning = [bool]($after -match 'Recording recovery information')
  }
}

function Invoke-BatchState {
  param(
    [Parameter(Mandatory)][string]$State,
    [string[]]$Hold = @(),
    [switch]$BlockJournal,
    [switch]$Large,
    [switch]$Running,
    [Parameter(Mandatory)][int]$Moved,
    [Parameter(Mandatory)][int]$Skipped
  )
  $box = New-Inbox $State -Large:$Large
  $root = $box.Root
  $store = Get-JournalStore $root
  $held = [Collections.Generic.List[IO.FileStream]]::new()
  $problems = [Collections.Generic.List[string]]::new()
  $app = $null
  try {
    $app = Start-FoundryApp -Exe $Exe -Environment @{ FOUNDRY_UI_LANGUAGE = 'en-US' }
    $app.Window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([Windows.Automation.WindowVisualState]::Normal)
    $app.Window.GetCurrentPattern([Windows.Automation.TransformPattern]::Pattern).Resize(900, 640)
    Start-Sleep -Milliseconds 800
    Set-FoundryValue $app 'Folder' $root
    Invoke-FoundryButton $app 'Scan'
    Wait-FoundryText $app 'Status' 'eligible' | Out-Null
    Wait-Enabled $app 'Move'
    if ($BlockJournal) {
      New-Item -ItemType Directory -Force -Path $journalRoot | Out-Null
      [IO.File]::WriteAllText($store, 'Blocks the journal folder of this inbox for the error state.')
    }
    foreach ($file in $Hold) { $held.Add((Hold-File (Join-Path $root $file))) }
    Invoke-FoundryButton $app 'Move'
    Invoke-FoundryButton $app 'PrimaryButton'
    $runCapture = if ($Running) { Get-RunningCapture $app (Join-Path $Out "$State.png") } else { $null }
    Wait-FoundryText $app 'Status' $(if ($BlockJournal) { 'Review the last batch' } else { 'skipped' }) -TimeoutMs $(if ($Running) { 120000 } else { 30000 }) | Out-Null
    foreach ($stream in $held) { $stream.Dispose() }
    $held.Clear()
    $image = if ($Running) { $runCapture.Image } else { Save-FoundryWindowImage $app (Join-Path $Out "$State.png") }
    $status = Get-FoundryValue $app 'Status'
    $counts = if ($BlockJournal) { $null } else { Get-Counts $app }
    $rows = @(Get-ResultRows $app)
    Stop-FoundryApp $app
    $app = $null
    $placement = Get-Placement $box

    if ($placement.original -ne $Skipped -or $placement.filed -ne $Moved) {
      $problems.Add("$($placement.filed) files are filed and $($placement.original) are in place; expected $Moved filed and $Skipped in place")
    }
    if ($Running) {
      if ($runCapture.MoveEnabled) { $problems.Add('Move was enabled while the batch ran') }
      if (-not $runCapture.StillRunning) { $problems.Add("the batch had ended before the window was captured; the status now reads: $($runCapture.StatusAfter)") }
    }
    if ($BlockJournal) {
      if ($status -notmatch 'Review the last batch') { $problems.Add("the status does not report that the batch could not start: $status") }
      if (-not [IO.File]::Exists($store)) { $problems.Add('the journal blocker was replaced, so the app may have written a journal it should not have') }
    } else {
      if ($counts.moved -ne $Moved -or $counts.skipped -ne $Skipped) { $problems.Add("the status counts are $($counts.moved) moved and $($counts.skipped) skipped; expected $Moved and $Skipped") }
      $movedRows = @($rows | Where-Object { $_ -match 'Moved to' }).Count
      $skippedRows = @($rows | Where-Object { $_ -match 'Skipped:' })
      if ($movedRows -ne $Moved -or $skippedRows.Count -ne $Skipped) { $problems.Add("the result rows show $movedRows moved and $($skippedRows.Count) skipped") }
      foreach ($file in $Hold) {
        if (-not @($skippedRows | Where-Object { $_.StartsWith("$file ", [StringComparison]::Ordinal) }).Count) { $problems.Add("no skipped row names $file") }
      }
      $journal = Get-JournalBatches $store
      if ($journal.batches -ne 1 -or $journal.unfinished -ne 0) { $problems.Add("the journal has $($journal.batches) batch(es), $($journal.unfinished) unfinished; expected one finished batch") }
    }
    [ordered]@{
      state = $State; passed = ($problems.Count -eq 0); problems = @($problems); status = $status; counts = $counts
      resultRows = $rows; placement = $placement; image = (Split-Path $image.Path -Leaf)
      windowWidth = $image.Width; windowHeight = $image.Height; dpi = $image.Dpi
      running = $(if ($Running) { [ordered]@{ statusDuringCapture = $runCapture.StatusDuring; moveEnabledDuringCapture = $runCapture.MoveEnabled; statusAfterCapture = $runCapture.StatusAfter } } else { $null })
    }
  } catch {
    $problems.Add($_.Exception.Message)
    [ordered]@{ state = $State; passed = $false; problems = @($problems) }
  } finally {
    foreach ($stream in $held) { $stream.Dispose() }
    if ($app) { Stop-FoundryApp $app }
    if (Test-Path -LiteralPath $store) { Remove-Item -LiteralPath $store -Recurse -Force -ErrorAction SilentlyContinue }
  }
}

$cases = @(
  @{ State = 'finished'; Moved = 4; Skipped = 0 },
  @{ State = 'partial'; Hold = @('invoice-2.txt'); Moved = 3; Skipped = 1 },
  @{ State = 'failed'; Hold = @('invoice-1.txt', 'invoice-2.txt', 'invoice-3.txt', 'invoice-4.txt'); Moved = 0; Skipped = 4 },
  @{ State = 'error'; BlockJournal = $true; Moved = 0; Skipped = 4 },
  @{ State = 'running'; Large = $true; Running = $true; Moved = 1; Skipped = 0 }
)
$states = [Collections.Generic.List[object]]::new()
foreach ($case in $cases) {
  try { $states.Add((Invoke-BatchState @case)) }
  catch { $states.Add([ordered]@{ state = $case.State; passed = $false; problems = @($_.Exception.Message) }) }
}
Remove-Item -LiteralPath $sandbox -Recurse -Force -ErrorAction SilentlyContinue

$passed = @($states | Where-Object { $_.passed }).Count -eq $cases.Count
$summary = [ordered]@{
  result = $(if ($passed) { 'passed' } else { 'failed' }); exe = $Exe; os = [Environment]::OSVersion.VersionString
  arch = $env:PROCESSOR_ARCHITECTURE; ranAt = (Get-Date).ToString('o'); states = @($states)
}
$summary | ConvertTo-Json -Depth 6 | Set-Content -Path (Join-Path $Out 'batch-states.json') -Encoding utf8
foreach ($state in $states) {
  if ($state.passed) { Write-Host "PASS $($state.state)" } else { Write-Host "FAIL $($state.state): $($state.problems -join '; ')" }
}
if (-not $passed) { exit 1 }
Write-Host 'PASS: finished, partial, failed, error and running batch states captured in en-US'
