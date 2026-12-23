<#
.SYNOPSIS
  Install -> launch -> update -> launch -> uninstall smoke test for signed test-flavor MSIX packages.
.DESCRIPTION
  Writes a JSON report. Only processes this script launches are stopped. Fails if the identity is already installed
  unless -ReplaceExisting is passed. This is packaging evidence only, not a UI, accessibility or workflow test.
  -Drive runs UI drive scripts (for example apps/<slug>/tests/ui/kill-mid-batch.ps1) against the installed first version,
  each called with -Exe <installed exe>, -AppUserModelId <PackageFamilyName>!App and -Out <DriveOut>. Exit code 0 passes.
#>
param(
  [Parameter(Mandatory)][string]$Package,
  [Parameter(Mandatory)][string]$Update,
  [Parameter(Mandatory)][string]$IdentityName,
  [Parameter(Mandatory)][string]$Report,
  # Framework packages (Windows App Runtime) to install with the app when the machine does not have them.
  [string[]]$Dependency = @(),
  [string[]]$Drive = @(),
  [string]$DriveOut = '',
  [switch]$ReplaceExisting
)
$ErrorActionPreference = 'Stop'
$steps = [System.Collections.Generic.List[object]]::new()
$launchedProcesses = [System.Collections.Generic.List[object]]::new()
$testPackageCouldBeInstalled = $false
function Add-Step($name, $ok, $detail) {
  $steps.Add([ordered]@{ step = $name; ok = [bool]$ok; detail = "$detail" })
  "{0,-5} {1}: {2}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $name, $detail
  if (-not $ok) { throw "$name failed: $detail" }
}
function Get-Installed { Get-AppxPackage -Name $IdentityName }
function Test-Launch($label) {
  $pkg = Get-Installed
  $exe = (Get-AppxPackageManifest $pkg).Package.Applications.Application.Executable
  $before = @(Get-Process | ForEach-Object Id)
  Start-Process "shell:AppsFolder\$($pkg.PackageFamilyName)!App"
  $proc = $null
  for ($i = 0; $i -lt 40 -and -not $proc; $i++) {
    Start-Sleep -Milliseconds 500
    $proc = Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($exe)) -ErrorAction SilentlyContinue |
      Where-Object { $_.Id -notin $before -and $_.Path -like "$($pkg.InstallLocation)*" -and $_.MainWindowHandle -ne 0 } |
      Select-Object -First 1
  }
  if ($proc) {
    $launchedProcesses.Add([ordered]@{
      id = $proc.Id; path = $proc.Path; started = $proc.StartTime.ToUniversalTime()
    })
  }
  Add-Step "launch $label" $proc "pid=$($proc.Id) title='$($proc.MainWindowTitle)' path=$($proc.Path)"
  Start-Sleep -Seconds 2
  $proc.Refresh()
  $responsive = -not $proc.HasExited -and $proc.Responding
  Add-Step "still responsive after 2s ($label)" $responsive "running=$(-not $proc.HasExited) responding=$($proc.Responding)"
  Stop-Process -Id $proc.Id
}

$result = 'fail'
try {
  $existing = Get-Installed
  if ($existing) {
    if (-not $ReplaceExisting) { throw "$IdentityName is already installed; pass -ReplaceExisting to remove it first." }
    Remove-AppxPackage $existing.PackageFullName
  }
  foreach ($p in $Package, $Update) {
    $sig = Get-AuthenticodeSignature $p
    Add-Step "signature $(Split-Path $p -Leaf)" ($sig.Status -eq 'Valid') "$($sig.Status) $($sig.SignerCertificate.Subject) sha256=$((Get-FileHash $p).Hash)"
  }
  # Set this before install so the finally block can remove a partially registered package too.
  $testPackageCouldBeInstalled = $true
  $dependencyArgs = if ($Dependency) { @{ DependencyPath = $Dependency } } else { @{} }
  Add-AppxPackage -Path $Package @dependencyArgs
  $v1 = Get-Installed
  Add-Step 'install' $v1 "$($v1.PackageFullName) status=$($v1.Status)"
  Test-Launch $v1.Version
  foreach ($driveScript in $Drive) {
    $exe = Join-Path $v1.InstallLocation (Get-AppxPackageManifest $v1).Package.Applications.Application.Executable
    $driveArgs = @{ Exe = $exe; AppUserModelId = "$($v1.PackageFamilyName)!App" }
    if ($DriveOut) { $driveArgs.Out = $DriveOut }
    $global:LASTEXITCODE = 0
    & $driveScript @driveArgs
    $driveExit = $LASTEXITCODE
    Add-Step "installed drive $(Split-Path $driveScript -Leaf)" ($driveExit -eq 0) "exit=$driveExit exe=$exe"
  }
  Add-AppxPackage -Path $Update @dependencyArgs
  $v2 = Get-Installed
  Add-Step 'update in place' ($v2 -and [version]$v2.Version -gt [version]$v1.Version -and $v2.PackageFamilyName -eq $v1.PackageFamilyName) "$($v1.Version) -> $($v2.Version) family=$($v2.PackageFamilyName)"
  Test-Launch $v2.Version
  Remove-AppxPackage $v2.PackageFullName
  Add-Step 'uninstall' (-not (Get-Installed)) 'package no longer registered for this user'
  $testPackageCouldBeInstalled = $false
  $result = 'pass'
} catch {
  if ($steps.Count -eq 0 -or $steps[-1].ok) { $steps.Add([ordered]@{ step = 'error'; ok = $false; detail = "$_" }); "FAIL  error: $_" }
} finally {
  foreach ($launched in $launchedProcesses) {
    try {
      $current = Get-Process -Id $launched.id -ErrorAction SilentlyContinue
      if ($current -and -not $current.HasExited -and $current.Path -eq $launched.path -and
          $current.StartTime.ToUniversalTime() -eq $launched.started) {
        Stop-Process -Id $current.Id -Force
      }
    } catch {
      $result = 'fail'
      $steps.Add([ordered]@{ step = 'cleanup launched process'; ok = $false; detail = "$_" })
      "FAIL  cleanup launched process: $_"
    }
  }
  if ($testPackageCouldBeInstalled) {
    try {
      $remaining = Get-Installed
      if ($remaining) { Remove-AppxPackage $remaining.PackageFullName }
      $remaining = Get-Installed
      if ($remaining) { throw 'Test package remained registered after cleanup.' }
      $steps.Add([ordered]@{ step = 'cleanup after failure'; ok = $true; detail = 'test package removed' })
    } catch {
      $result = 'fail'
      $steps.Add([ordered]@{ step = 'cleanup after failure'; ok = $false; detail = "$_" })
      "FAIL  cleanup after failure: $_"
    }
  }
  $os = Get-CimInstance Win32_OperatingSystem
  [ordered]@{
    result = $result; identity = $IdentityName; utc = (Get-Date).ToUniversalTime().ToString('o')
    os = "$($os.Caption) $($os.Version)"; arch = $env:PROCESSOR_ARCHITECTURE; steps = $steps
  } | ConvertTo-Json -Depth 4 | Set-Content -Path $Report -Encoding utf8
  "Report: $Report ($result)"
}
if ($result -ne 'pass') { exit 1 }
