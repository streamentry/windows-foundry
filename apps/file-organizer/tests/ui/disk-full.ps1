<#
Release checklist item 2.3 (docs/releases/file-organizer.md): disk full.

Makes a 64 MB NTFS volume (a fixed virtual disk attached on a free drive letter), fills it until it refuses a 64 KB write,
and runs the invoice task through the app's window on that volume, in three launches:
  1. Full volume. Read and confirm the invoices, then File invoices. Every invoice must be at exactly one of its two paths
     with its original SHA-256: filed, or held back and still in place. Save handoff must be refused, and no handoff CSV or
     temporary report may be left behind. If anything was filed, Undo batches must leave every invoice at exactly one path.
  2. The filler file is deleted, so space returns. Undo batches until every invoice is back at its original path. Read,
     confirm and file them again: every invoice must now be filed. Save handoff must write one CSV naming every supplier.
  3. Undo batches until every invoice is back at its original path with its original SHA-256.
Positive control, first: while the volume is full it must refuse a 64 KB write. If it accepts one, the run fails instead of
reporting that the app handled a full disk.

Limits (state them with any result): one fixed 64 MB NTFS volume made from a virtual disk, filled with ordinary file data;
it shows the behaviour on that volume, not on every disk. Removable and network volumes are refused by the app by design
and are not tested here. The run uses an administrator account; a standard user and a real OneDrive folder are not covered.

Needs an elevated session, because it attaches a virtual disk and assigns it a drive letter. The exe is the app of an
installed MSIX package when -AppUserModelId is given (tools/msix-smoke.ps1 passes it), or the published exe otherwise.

Usage: powershell -File disk-full.ps1 -Exe <FileOrganizer.App.exe> [-AppUserModelId <PackageFamilyName>!App] [-Invoices 12] [-Out <folder>]
Exit code 0 means every check passed; the summary is written to <Out>\disk-full.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$AppUserModelId = '',
  [ValidateRange(2, 30)][int]$Invoices = 12,
  [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'invoice-disk-full-ui')
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'InvoiceJournal.psm1') -Force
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

# Synthetic invoices with every field labeled, so each can be confirmed as pre-filled. The app files each one as
# Filed\2026-11\<date> <supplier> <id>.txt.
$invoiceList = @(1..$Invoices | ForEach-Object {
  $n = $_
  [pscustomobject]@{
    Name = 'invoice-{0:D3}.txt' -f $n
    Supplier = "Disk Full Supplier $n"
    Id = "DF-$n"
    Date = '2026-11-{0:D2}' -f $n
    Total = '{0}.25' -f ($n * 10)
    Hash = $null
  }
})

$result = 'failed'
$failure = $null
$app = $null
$vhd = Join-Path $env:USERPROFILE "invoice-disk-full-$tag.vhd"
$vhdCreated = $false
$letter = $null
$inbox = $null
$sandbox = $null
$filler = $null
$journalName = $null
$journalRoots = @(Get-InvoiceJournalRoots -AppUserModelId $AppUserModelId)

function Invoke-DiskPart([string[]]$lines) {
  <# Runs one diskpart script and throws when it fails. Returns its output lines. #>
  $scriptPath = Join-Path $env:TEMP ("invoice-diskpart-$tag-" + [Guid]::NewGuid().ToString('N').Substring(0, 6) + '.txt')
  [IO.File]::WriteAllLines($scriptPath, $lines, [Text.Encoding]::ASCII)
  try {
    $output = @(& diskpart.exe /s $scriptPath)
    $code = $LASTEXITCODE
  } finally {
    Remove-Item -LiteralPath $scriptPath -Force -ErrorAction SilentlyContinue
  }
  if ($code -ne 0 -or ($output -match 'DiskPart has encountered an error')) {
    throw "diskpart failed (exit $code): $($output -join ' | ')"
  }
  $output
}

function Remove-TestVolume {
  <# Detaches the virtual disk and deletes its file; the volume's contents go with it. #>
  try { Dismount-DiskImage -ImagePath $vhd -ErrorAction Stop | Out-Null }
  catch {
    try { Invoke-DiskPart @("select vdisk file=`"$vhd`"", 'detach vdisk') | Out-Null }
    catch { Write-Host "Could not detach ${vhd}: $($_.Exception.Message)" }
  }
  Remove-Item -LiteralPath $vhd -Force -ErrorAction SilentlyContinue
}

function Get-OriginalPath($inv) { Join-Path $inbox $inv.Name }
function Get-FiledPath($inv) { Join-Path $inbox ('Filed\2026-11\{0} {1} {2}.txt' -f $inv.Date, $inv.Supplier, $inv.Id) }
function Get-InvoiceText($inv) { "Supplier: $($inv.Supplier)`nInvoice ID: $($inv.Id)`nDate: $($inv.Date)`nCurrency: EUR`nTotal: $($inv.Total)`n" }

function Fill-Volume {
  <# Writes zeros into the filler file until the volume refuses a write. Shrinking chunks use the last free clusters too. #>
  $stream = [IO.File]::Open($filler, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
  try {
    foreach ($size in @(1MB, 64KB, 4KB, 512)) {
      $chunk = New-Object byte[] $size
      $refused = $false
      while (-not $refused) {
        if ($stream.Length -gt 512MB) { throw 'The filler passed 512 MB without the volume refusing a write; this is not the 64 MB test volume.' }
        try {
          $stream.Write($chunk, 0, $size)
          $stream.Flush()
        } catch [IO.IOException] {
          $refused = $true
        }
      }
    }
  } finally {
    try { $stream.Dispose() } catch [IO.IOException] { }
  }
}

function Get-RefusedWrite {
  <# The HRESULT of a refused 64 KB write to the full volume, or $null when the volume accepts it. #>
  $probe = Join-Path $sandbox 'probe.bin'
  try {
    [IO.File]::WriteAllBytes($probe, (New-Object byte[] 65536))
    return $null
  } catch [IO.IOException] {
    return ('0x{0:X8}' -f $_.Exception.HResult)
  } finally {
    Remove-Item -LiteralPath $probe -Force -ErrorAction SilentlyContinue
  }
}

function Get-Placement {
  <# Each invoice's place: 'original' or 'filed'. Throws unless every invoice is at exactly one of its two paths with its
     original SHA-256, and the inbox holds no other file apart from the CSV exports. #>
  param([string]$When)
  $places = [ordered]@{}
  $known = @{}
  foreach ($inv in $invoiceList) {
    $original = Get-OriginalPath $inv
    $filed = Get-FiledPath $inv
    $known[$original] = $true
    $known[$filed] = $true
    $atOriginal = [IO.File]::Exists($original)
    $atFiled = [IO.File]::Exists($filed)
    if ($atOriginal -and $atFiled) { throw "${When}: $($inv.Name) is at both of its paths" }
    if (-not $atOriginal -and -not $atFiled) { throw "${When}: $($inv.Name) is at neither of its paths" }
    $where = if ($atOriginal) { $original } else { $filed }
    if ((Get-Hash $where) -ne $inv.Hash) { throw "${When}: $($inv.Name) changed content" }
    $places[$inv.Name] = if ($atOriginal) { 'original' } else { 'filed' }
  }
  $extra = @(Get-ChildItem -LiteralPath $inbox -Recurse -File | Where-Object { $_.Extension -ne '.csv' -and -not $known.ContainsKey($_.FullName) })
  if ($extra.Count) { throw "${When}: unexpected files in the inbox: $($extra.FullName -join ', ')" }
  $places
}

function Count-Place($places, [string]$place) { @($places.Values | Where-Object { $_ -eq $place }).Count }

function Get-Files([string]$filter) { @(Get-ChildItem -LiteralPath $inbox -File -Filter $filter) }

function Open-App {
  $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  Maximize-FoundryWindow $app
  Set-FoundryValue $app 'Folder' $inbox
  $app
}

function Confirm-Dialog($app) { Invoke-FoundryButton $app 'PrimaryButton' }

function Read-Invoices($app) {
  Invoke-FoundryButton $app 'Invoices'
  Wait-FoundryEnabled $app 'Invoices'
  for ($n = 0; $n -lt $invoiceList.Count; $n++) {
    Wait-FoundryEnabled $app 'ConfirmButton' 10000
    Invoke-FoundryButton $app 'ConfirmButton'
  }
  Wait-FoundryEnabled $app 'FileInvoices'
}

function File-Invoices($app) {
  <# File invoices disables Handoff while the batch runs and its dialog is open, so waiting for Handoff waits for the batch. #>
  Invoke-FoundryButton $app 'FileInvoices'
  Confirm-Dialog $app
  Wait-FoundryEnabled $app 'Handoff'
  Get-FoundryValue $app 'Status'
}

function Save-Handoff($app) {
  <# The suggested CSV path is in the inbox, so on the full volume the export writes to the full volume. #>
  Invoke-FoundryButton $app 'Handoff'
  Confirm-Dialog $app
  Wait-FoundryEnabled $app 'Handoff'
  Get-FoundryValue $app 'Status'
}

function Undo-Batch($app) {
  <# Recovery is disabled while the undo runs and its dialog is open. Call only when a batch has files to restore. #>
  Invoke-FoundryButton $app 'Recovery'
  Confirm-Dialog $app
  Wait-FoundryEnabled $app 'Recovery'
  Get-FoundryValue $app 'Status'
}

function Undo-UntilOriginal($app, [string]$when) {
  <# Undoes batches until every invoice is back at its original path. At most four undos, then the run fails. #>
  for ($round = 1; $round -le 4; $round++) {
    $places = Get-Placement "${when}, before undo $round"
    if ((Count-Place $places 'filed') -eq 0) { return }
    $status = Undo-Batch $app
    Write-Step 'undo' @{ when = $when; round = $round; status = $status }
  }
  $places = Get-Placement "${when}, after four undos"
  if ((Count-Place $places 'filed') -ne 0) { throw "${when}: invoices are still filed after four undos" }
}

try {
  $principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
  if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'This drive attaches a virtual disk and assigns it a drive letter, so it must run in an elevated (administrator) PowerShell.'
  }

  # 0. A 64 MB NTFS volume on a free drive letter, made from a virtual disk.
  $taken = @([IO.DriveInfo]::GetDrives() | ForEach-Object { $_.Name.Substring(0, 1).ToUpperInvariant() })
  $letter = @('V', 'W', 'X', 'Y', 'Z', 'U', 'T', 'S', 'R', 'Q', 'P', 'O', 'N', 'M') | Where-Object { $taken -notcontains $_ } | Select-Object -First 1
  if (-not $letter) { throw 'No free drive letter for the test volume.' }
  $vhdCreated = $true
  Invoke-DiskPart @(
    "create vdisk file=`"$vhd`" maximum=64 type=fixed",
    "select vdisk file=`"$vhd`"",
    'attach vdisk'
  ) | Out-Null
  $image = $null
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not $image -or -not $image.Attached) {
    if ($clock.Elapsed.TotalSeconds -gt 30) { throw "The virtual disk did not attach within 30 s: $vhd" }
    Start-Sleep -Milliseconds 300
    $image = Get-DiskImage -ImagePath $vhd
  }
  $number = ($image | Get-Disk).Number
  if ((Get-Disk -Number $number).IsOffline) { Set-Disk -Number $number -IsOffline $false }
  if ((Get-Disk -Number $number).IsReadOnly) { Set-Disk -Number $number -IsReadOnly $false }
  if ((Get-Disk -Number $number).PartitionStyle -eq 'RAW') { Initialize-Disk -Number $number -PartitionStyle MBR }
  New-Partition -DiskNumber $number -UseMaximumSize -DriveLetter $letter | Out-Null
  Start-Sleep -Seconds 2
  Format-Volume -DriveLetter $letter -FileSystem NTFS -NewFileSystemLabel "FOUNDRYFULL$tag" -Force -Confirm:$false | Out-Null
  $drive = New-Object -TypeName IO.DriveInfo -ArgumentList "$letter`:\"
  if ($drive.DriveType -ne [IO.DriveType]::Fixed -or $drive.DriveFormat -ne 'NTFS') {
    throw "The test volume is $($drive.DriveType) $($drive.DriveFormat), not a fixed NTFS volume"
  }
  $facts.volume = [ordered]@{ drive = "$letter`:"; type = [string]$drive.DriveType; format = $drive.DriveFormat; totalBytes = $drive.TotalSize }
  Write-Step 'volume-ready' @{ drive = "$letter`:"; totalBytes = $drive.TotalSize }

  # Not under %TEMP% or %LOCALAPPDATA%: writes there by an MSIX-installed app are redirected into its package.
  $sandbox = "$letter`:\invoice-disk-full-$tag"
  $inbox = Join-Path $sandbox 'inbox'
  New-Item -ItemType Directory -Force -Path $inbox | Out-Null
  $inbox = (Get-Item -LiteralPath $inbox).FullName
  $filler = Join-Path $sandbox 'filler.bin'
  $journalName = Get-InvoiceJournalName -Inbox $inbox
  if (Find-InvoiceJournal -Roots $journalRoots -Name $journalName) { throw 'A journal already exists for the temporary inbox' }

  foreach ($inv in $invoiceList) {
    $path = Get-OriginalPath $inv
    [IO.File]::WriteAllText($path, (Get-InvoiceText $inv))
    $inv.Hash = Get-Hash $path
  }
  $facts.invoicesWritten = $invoiceList.Count

  # 1. Fill the volume, then check that it refuses a write (the positive control for everything below).
  $facts.freeBytesBeforeFill = $drive.AvailableFreeSpace
  Fill-Volume
  $refused = Get-RefusedWrite
  if (-not $refused) { throw 'The volume still accepts a 64 KB write after the fill, so the run cannot show disk-full behaviour.' }
  $facts.refusedWriteHResult = $refused
  $facts.freeBytesAfterFill = $drive.AvailableFreeSpace
  Write-Step 'volume-full' @{ refusedWrite = $refused; freeBytes = $facts.freeBytesAfterFill }

  # 2. Launch 1, on the full volume: read, confirm and file; the handoff export must be refused; undo.
  $app = Open-App
  Write-Step 'launched' @{ startupMs = $app.StartupMs; volume = 'full' }
  Read-Invoices $app
  $facts.readStatusFullVolume = Get-FoundryValue $app 'Status'
  $facts.filingStatusFullVolume = File-Invoices $app
  $places = Get-Placement 'after File invoices on the full volume'
  $facts.filedOnFullVolume = Count-Place $places 'filed'
  $facts.heldOnFullVolume = Count-Place $places 'original'
  Write-Step 'filed-on-full-volume' @{ filed = $facts.filedOnFullVolume; held = $facts.heldOnFullVolume; status = $facts.filingStatusFullVolume }

  $facts.exportStatusFullVolume = Save-Handoff $app
  if ((Get-Files 'invoice-handoff-*.csv').Count) { throw 'A handoff CSV was written to the full volume' }
  if ((Get-Files '.invoice-report-*').Count) { throw 'A temporary report file was left on the full volume' }
  $null = Get-Placement 'after the refused handoff export'
  Write-Step 'export-refused' @{ status = $facts.exportStatusFullVolume }

  if ($facts.filedOnFullVolume -gt 0) {
    $facts.undoStatusFullVolume = Undo-Batch $app
    $places = Get-Placement 'after Undo batches on the full volume'
    $facts.restoredOnFullVolume = Count-Place $places 'original'
    Write-Step 'undo-on-full-volume' @{ restored = $facts.restoredOnFullVolume }
  }
  Close-FoundryApp $app
  $app = $null

  # 3. Space returns: delete the filler, then undo what is still filed, file every invoice again and save the handoff.
  Remove-Item -LiteralPath $filler -Force
  $facts.freeBytesAfterFree = (New-Object -TypeName IO.DriveInfo -ArgumentList "$letter`:\").AvailableFreeSpace
  if ($facts.freeBytesAfterFree -lt 16MB) { throw "Only $($facts.freeBytesAfterFree) bytes are free after the filler was deleted" }
  Write-Step 'space-freed' @{ freeBytes = $facts.freeBytesAfterFree }

  $app = Open-App
  Write-Step 'launched' @{ startupMs = $app.StartupMs; volume = 'free' }
  Undo-UntilOriginal $app 'before filing with space'
  Read-Invoices $app
  $facts.filingStatusWithSpace = File-Invoices $app
  $places = Get-Placement 'after File invoices with space'
  if ((Count-Place $places 'filed') -ne $invoiceList.Count) {
    throw "Only $(Count-Place $places 'filed') of $($invoiceList.Count) invoices were filed with space available"
  }
  $facts.handoffStatusWithSpace = Save-Handoff $app
  $csvs = Get-Files 'invoice-handoff-*.csv'
  if ($csvs.Count -ne 1) { throw "Expected one handoff CSV with space available; found $($csvs.Count)" }
  $csv = Get-Content -LiteralPath $csvs[0].FullName -Raw
  foreach ($inv in $invoiceList) {
    if (-not $csv.Contains($inv.Supplier)) { throw "The handoff CSV does not name $($inv.Supplier)" }
  }
  $facts.suppliersInHandoff = $invoiceList.Count
  Write-Step 'filed-and-exported-with-space' @{ filed = $invoiceList.Count; csv = $csvs[0].Name }
  Close-FoundryApp $app
  $app = $null

  # 4. Launch 3: undo everything; every invoice back at its original path with its original SHA-256.
  $app = Open-App
  Write-Step 'launched' @{ startupMs = $app.StartupMs; volume = 'free, final undo' }
  Undo-UntilOriginal $app 'final undo'
  $places = Get-Placement 'after the final undo'
  if ((Count-Place $places 'original') -ne $invoiceList.Count) { throw 'Not every invoice is back at its original path' }
  Write-Step 'verified' @{ invoices = $invoiceList.Count }
  Close-FoundryApp $app
  $app = $null
  $result = 'passed'
} catch {
  $failure = $_.Exception.Message
  Write-Host "FAILED: $failure"
} finally {
  if ($app) { Stop-FoundryApp $app }
  if ($result -ne 'passed' -and $inbox -and (Test-Path -LiteralPath $inbox)) {
    $facts.inboxAtEnd = @(Get-ChildItem -LiteralPath $inbox -Recurse -File | ForEach-Object {
      '{0} ({1} bytes)' -f $_.FullName.Substring($inbox.Length + 1), $_.Length })
  }
  if ($journalName) { $facts.journalFound = Find-InvoiceJournal -Roots $journalRoots -Name $journalName }
  if ($vhdCreated) { Remove-TestVolume }
  $summary = [ordered]@{
    result = $result; failure = $failure; exe = $Exe; appUserModelId = $AppUserModelId; invoices = $Invoices
    facts = $facts; os = [Environment]::OSVersion.VersionString; arch = $env:PROCESSOR_ARCHITECTURE
    ranAt = (Get-Date).ToString('o'); steps = $log
  }
  $summary | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 (Join-Path $Out 'disk-full.json')
  if ($result -eq 'passed' -and $journalName) {
    foreach ($root in $journalRoots) { Remove-Item -LiteralPath (Join-Path $root $journalName) -Recurse -Force -ErrorAction SilentlyContinue }
  }
}
if ($result -ne 'passed') { exit 1 }
