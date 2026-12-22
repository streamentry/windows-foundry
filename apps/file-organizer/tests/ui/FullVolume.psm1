<#
Fixed 64 MB NTFS test volumes for the Invoice Inbox disk-full drives (release checklist item 2.3): disk-full.ps1 and
category-move-full.ps1. A virtual disk is attached on a free drive letter, formatted NTFS, and filled with zeros until the
volume refuses a write. Creating a virtual disk and assigning it a drive letter needs an elevated session.
#>
Set-StrictMode -Version Latest

function Invoke-FullTestDiskPart {
  <# Runs one diskpart script and throws when it fails. Returns its output lines. #>
  param([Parameter(Mandatory)][string[]]$Lines)
  $scriptPath = Join-Path $env:TEMP ('invoice-diskpart-' + [Guid]::NewGuid().ToString('N').Substring(0, 12) + '.txt')
  [IO.File]::WriteAllLines($scriptPath, $Lines, [Text.Encoding]::ASCII)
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

function New-FullTestVolume {
  <# Creates a fixed 64 MB virtual disk at ImagePath, formats it NTFS with Label on a free drive letter, and returns the letter. #>
  param([Parameter(Mandatory)][string]$ImagePath, [Parameter(Mandatory)][string]$Label)
  $taken = @([IO.DriveInfo]::GetDrives() | ForEach-Object { $_.Name.Substring(0, 1).ToUpperInvariant() })
  $letter = @('V', 'W', 'X', 'Y', 'Z', 'U', 'T', 'S', 'R', 'Q', 'P', 'O', 'N', 'M') | Where-Object { $taken -notcontains $_ } | Select-Object -First 1
  if (-not $letter) { throw 'No free drive letter for the test volume.' }
  Invoke-FullTestDiskPart @(
    "create vdisk file=`"$ImagePath`" maximum=64 type=fixed",
    "select vdisk file=`"$ImagePath`"",
    'attach vdisk'
  ) | Out-Null
  $image = $null
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not $image -or -not $image.Attached) {
    if ($clock.Elapsed.TotalSeconds -gt 30) { throw "The virtual disk did not attach within 30 s: $ImagePath" }
    Start-Sleep -Milliseconds 300
    $image = Get-DiskImage -ImagePath $ImagePath
  }
  $number = ($image | Get-Disk).Number
  if ((Get-Disk -Number $number).IsOffline) { Set-Disk -Number $number -IsOffline $false }
  if ((Get-Disk -Number $number).IsReadOnly) { Set-Disk -Number $number -IsReadOnly $false }
  if ((Get-Disk -Number $number).PartitionStyle -eq 'RAW') { Initialize-Disk -Number $number -PartitionStyle MBR }
  New-Partition -DiskNumber $number -UseMaximumSize -DriveLetter $letter | Out-Null
  Start-Sleep -Seconds 2
  Format-Volume -DriveLetter $letter -FileSystem NTFS -NewFileSystemLabel $Label -Force -Confirm:$false | Out-Null
  $letter
}

function Remove-FullTestVolume {
  <# Detaches the virtual disk and deletes its file; the volume's contents go with it. #>
  param([Parameter(Mandatory)][string]$ImagePath)
  try { Dismount-DiskImage -ImagePath $ImagePath -ErrorAction Stop | Out-Null }
  catch {
    try { Invoke-FullTestDiskPart @("select vdisk file=`"$ImagePath`"", 'detach vdisk') | Out-Null }
    catch { Write-Host "Could not detach ${ImagePath}: $($_.Exception.Message)" }
  }
  Remove-Item -LiteralPath $ImagePath -Force -ErrorAction SilentlyContinue
}

function Write-FullTestFiller {
  <# Writes zeros into Filler until the volume refuses a write. Shrinking chunks use the last free clusters too. #>
  param([Parameter(Mandatory)][string]$Filler)
  $stream = [IO.File]::Open($Filler, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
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

function Get-FullTestRefusedWrite {
  <# The HRESULT of a refused 64 KB write into Folder on the full volume, or $null when the volume accepts it. #>
  param([Parameter(Mandatory)][string]$Folder)
  $probe = Join-Path $Folder 'probe.bin'
  try {
    [IO.File]::WriteAllBytes($probe, (New-Object byte[] 65536))
    return $null
  } catch [IO.IOException] {
    return ('0x{0:X8}' -f $_.Exception.HResult)
  } finally {
    Remove-Item -LiteralPath $probe -Force -ErrorAction SilentlyContinue
  }
}

Export-ModuleMember -Function Invoke-FullTestDiskPart, New-FullTestVolume, Remove-FullTestVolume, Write-FullTestFiller, Get-FullTestRefusedWrite
