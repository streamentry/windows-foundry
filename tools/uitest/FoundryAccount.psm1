# Temporary standard (non-administrator) local accounts for UI drives that must run an app as an ordinary user.
# Shared by apps/file-organizer/tests/ui/networking-blocked.ps1 and outbound-traffic.ps1. Import with:
#   Import-Module (Join-Path $repo 'tools\uitest\FoundryAccount.psm1') -Force
# Every function except Get-FoundryProcessUser needs an elevated session: they create a local account and change folder rights.
Set-StrictMode -Version Latest

# The LocalAccounts cmdlets load on Windows PowerShell 5.1; PowerShell 7 needs the compatibility import.
if (-not (Get-Command New-LocalUser -ErrorAction SilentlyContinue)) { Import-Module Microsoft.PowerShell.LocalAccounts -UseWindowsPowerShell }

function Assert-FoundryElevated {
  <# Throws unless the session is an administrator. -Reason starts the message, for example 'This drive adds firewall rules, so it'. #>
  param([string]$Reason = 'This drive')
  $principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
  if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "$Reason must run in an elevated (administrator) PowerShell."
  }
}

function New-FoundryStandardAccount {
  <# Creates the local account FoStd<Tag>, which is not an administrator. The password is random, kept in memory only and never
     printed. Returns @{ Name; Credential; Profile; LocalAppData }. The profile folder does not exist until the account first
     logs on, so the first launch under the account is a cold start. -Tag is eight lowercase hex digits. #>
  param([Parameter(Mandatory)][string]$Tag)
  if ($Tag -notmatch '^[0-9a-f]{8}$') { throw "The tag must be eight lowercase hex digits: $Tag" }
  $name = "FoStd$Tag"
  # Windows' password policy needs three of four kinds of character. A plain random draw from these sets lacks a digit about 2%
  # of the time, and New-LocalUser then fails with InvalidPasswordException (the first MSIX run to create the account failed
  # that way, run 51640340696). So the password holds one character of each kind, and the characters are shuffled.
  $upper = 'ABCDEFGHJKLMNPQRSTUVWXYZ'
  $lower = 'abcdefghijkmnopqrstuvwxyz'
  $digits = '23456789'
  $pick = { param([string]$set) $set[[Security.Cryptography.RandomNumberGenerator]::GetInt32($set.Length)] }
  $chars = @((& $pick $upper), (& $pick $lower), (& $pick $digits)) + @(1..21 | ForEach-Object { & $pick ($upper + $lower + $digits) })
  $password = -join ($chars | Sort-Object { Get-Random })
  $secure = ConvertTo-SecureString $password -AsPlainText -Force
  $password = $null
  New-LocalUser -Name $name -Password $secure -PasswordNeverExpires -AccountNeverExpires -Description 'Foundry UI drive, temporary' | Out-Null
  try {
    $admins = @(Get-LocalGroupMember -SID 'S-1-5-32-544' | Where-Object { $_.Name -like "*\$name" })
    if ($admins.Count) { throw "$name is an administrator" }
  } catch {
    Remove-LocalUser -Name $name -ErrorAction SilentlyContinue
    throw
  }
  $profile = Join-Path $env:SystemDrive "Users\$name"
  [pscustomobject]@{
    Name = $name
    Credential = [pscredential]::new(".\$name", $secure)
    Profile = $profile
    LocalAppData = Join-Path $profile 'AppData\Local'
  }
}

function Grant-FoundryAccountFolder {
  <# Gives the account read and execute ('Read') or modify ('Modify') on a folder and everything under it. #>
  param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string]$Account, [Parameter(Mandatory)][ValidateSet('Read', 'Modify')][string]$Access)
  $rights = if ($Access -eq 'Modify') { 'M' } else { 'RX' }
  icacls $Path /grant "${Account}:(OI)(CI)$rights" /T | Out-Null
  if ($LASTEXITCODE -ne 0) { throw "icacls could not give $Account $Access on $Path" }
}

function New-FoundryAccountWorkspace {
  <# Makes <ProgramData>\<Prefix>-<Tag> with two folders: app, a copy of the exe's folder that the account can read, and work,
     which the account can modify. Returns @{ Root; AppDir; Exe; Work }, where Exe is the copy's exe to launch. #>
  param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$Tag, [Parameter(Mandatory)][string]$Account, [string]$Prefix = 'FoundryUi')
  $root = Join-Path $env:ProgramData "$Prefix-$Tag"
  $appDir = Join-Path $root 'app'
  $work = Join-Path $root 'work'
  New-Item -ItemType Directory -Force -Path $appDir, $work | Out-Null
  Copy-Item -Path (Join-Path (Split-Path $Exe -Parent) '*') -Destination $appDir -Recurse -Force
  Grant-FoundryAccountFolder -Path $appDir -Account $Account -Access Read
  Grant-FoundryAccountFolder -Path $work -Account $Account -Access Modify
  [pscustomobject]@{ Root = $root; AppDir = $appDir; Exe = (Join-Path $appDir (Split-Path $Exe -Leaf)); Work = $work }
}

function Get-FoundryProcessUser {
  <# The name of the account that owns a process. #>
  param([Parameter(Mandatory)][int]$ProcessId)
  $process = Get-CimInstance -ClassName Win32_Process -Filter "ProcessId = $ProcessId"
  if (-not $process) { throw "No process $ProcessId" }
  (Invoke-CimMethod -InputObject $process -MethodName GetOwner).User
}

function Remove-FoundryStandardAccount {
  <# Removes the account and its profile folder when they exist. Returns @{ accountRemoved; profileRemoved }. The copied app
     folder and the work folder are not touched; the caller removes them. #>
  param([Parameter(Mandatory)]$Account)
  Remove-LocalUser -Name $Account.Name -ErrorAction SilentlyContinue
  $accountRemoved = -not (Get-LocalUser -Name $Account.Name -ErrorAction SilentlyContinue)
  Get-CimInstance -ClassName Win32_UserProfile -ErrorAction SilentlyContinue | Where-Object { $_.LocalPath -eq $Account.Profile } | Remove-CimInstance -ErrorAction SilentlyContinue
  [ordered]@{ accountRemoved = $accountRemoved; profileRemoved = -not (Test-Path -LiteralPath $Account.Profile) }
}

# A package installed for the administrator can be registered for a standard account, activated and removed for it, but only
# while the account's logon session is open: a -Credential process that ends takes its logon session with it, and removing the
# package then failed with "a user was logged off" (MSIX run 51638037185). So one worker process stays logged on as the account
# for the whole drive, and every step is sent to it as a job. Jobs are short scripts in <control>\jobs, run in order by the
# worker, and each leaves <results>\<job>.status.json. Do not use exit in a job: it would end the worker.
$script:FoundryWorkerScript = @'
param([Parameter(Mandatory)][string]$Control, [Parameter(Mandatory)][string]$Results)
$jobs = Join-Path $Control 'jobs'
$stop = Join-Path $Control 'stop.flag'
while (-not (Test-Path -LiteralPath $stop)) {
  foreach ($file in @(Get-ChildItem -LiteralPath $jobs -Filter '*.ps1' -File | Sort-Object Name)) {
    $status = [ordered]@{ job = $file.BaseName; user = $env:USERNAME; ok = $false; error = $null }
    try {
      & $file.FullName
      $status['ok'] = $true
    } catch {
      $status['error'] = "$($_.Exception.GetType().FullName): $($_.Exception.Message)"
    }
    [pscustomobject]$status | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $Results "$($file.BaseName).status.json") -Encoding utf8
    Remove-Item -LiteralPath $file.FullName -Force
  }
  Start-Sleep -Milliseconds 300
}
'@

function New-FoundryAccountSandbox {
  <# Makes <ProgramData>\<Prefix>-<Tag> with three folders, all of which the account can modify: work (a drive's inbox lives
     here), results (the account's job results) and control (plans, jobs, the worker script and its stop flag). Nothing is
     copied: a package installed for the administrator runs from its own folder, which the account can read.
     Returns @{ Root; Work; Results; Control }. -Tag is eight lowercase hex digits. #>
  param([Parameter(Mandatory)][string]$Tag, [Parameter(Mandatory)][string]$Account, [string]$Prefix = 'FoundryUi')
  if ($Tag -notmatch '^[0-9a-f]{8}$') { throw "The tag must be eight lowercase hex digits: $Tag" }
  $root = Join-Path $env:ProgramData "$Prefix-$Tag"
  $sandbox = [pscustomobject]@{
    Root = $root
    Work = (Join-Path $root 'work')
    Results = (Join-Path $root 'results')
    Control = (Join-Path $root 'control')
  }
  New-Item -ItemType Directory -Force -Path $sandbox.Work, $sandbox.Results, (Join-Path $sandbox.Control 'jobs') | Out-Null
  foreach ($folder in $sandbox.Work, $sandbox.Results, $sandbox.Control) { Grant-FoundryAccountFolder -Path $folder -Account $Account -Access Modify }
  $sandbox
}

function Start-FoundryAccountSession {
  <# Starts the worker as the account (-Credential) and returns @{ Account; Sandbox; Process; Sequence }. Stop it with
     Stop-FoundryAccountSession, before the account is removed. Send work with Invoke-FoundryAccountJob. #>
  param([Parameter(Mandatory)]$Account, [Parameter(Mandatory)]$Sandbox)
  $worker = Join-Path $Sandbox.Control 'worker.ps1'
  Set-Content -LiteralPath $worker -Value $script:FoundryWorkerScript -Encoding utf8
  $arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$worker`" -Control `"$($Sandbox.Control)`" -Results `"$($Sandbox.Results)`""
  # The worker gets this process's environment, so it gets the account's own profile folders instead, as Start-FoundryApp
  # -Environment gives the published exe. Add-Type writes its temporary files to TEMP, which would be the runner's otherwise.
  $temp = Join-Path $Account.LocalAppData 'Temp'
  $environment = @{ USERPROFILE = $Account.Profile; LOCALAPPDATA = $Account.LocalAppData; APPDATA = (Join-Path $Account.Profile 'AppData\Roaming'); TEMP = $temp; TMP = $temp }
  $saved = @{}
  foreach ($key in $environment.Keys) { $saved[$key] = [Environment]::GetEnvironmentVariable($key); [Environment]::SetEnvironmentVariable($key, $environment[$key]) }
  try {
    $process = Start-Process -FilePath 'powershell.exe' -ArgumentList $arguments -Credential $Account.Credential -WorkingDirectory $Sandbox.Work -PassThru
  } catch {
    throw "Could not start the worker as $($Account.Name) ($($_.Exception.GetType().FullName), HResult $($_.Exception.HResult)): $($_.Exception.Message)"
  } finally {
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key]) }
  }
  [pscustomobject]@{ Account = $Account; Sandbox = $Sandbox; Process = $process; Sequence = 0 }
}

function Invoke-FoundryAccountJob {
  <# Runs a PowerShell script in the account's worker and waits for it. Returns its status: @{ ok; error }. An error inside the
     script fails the job; the worker continues with the next one. #>
  param([Parameter(Mandatory)]$Session, [Parameter(Mandatory)][string]$Name, [Parameter(Mandatory)][string]$Text, [int]$TimeoutSeconds = 600)
  if ($Session.Process.HasExited) { throw "The account's worker for $($Session.Account.Name) has ended (exit code $($Session.Process.ExitCode))." }
  $Session.Sequence++
  $id = '{0:D3}-{1}' -f $Session.Sequence, $Name
  $job = Join-Path $Session.Sandbox.Control "jobs\$id.ps1"
  Set-Content -LiteralPath "$job.tmp" -Value $Text -Encoding utf8
  Rename-Item -LiteralPath "$job.tmp" -NewName "$id.ps1"
  $statusPath = Join-Path $Session.Sandbox.Results "$id.status.json"
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while ($true) {
    if (Test-Path -LiteralPath $statusPath) {
      try { return (Get-Content -Raw -LiteralPath $statusPath | ConvertFrom-Json) } catch { }   # still being written
    }
    if ($Session.Process.HasExited) { throw "The account's worker ended while job $id ran (exit code $($Session.Process.ExitCode))." }
    if ($clock.Elapsed.TotalSeconds -gt $TimeoutSeconds) { throw "Job $id did not finish as $($Session.Account.Name) within $TimeoutSeconds s." }
    Start-Sleep -Milliseconds 200
  }
}

function Stop-FoundryAccountSession {
  <# Asks the worker to finish, waits up to 20 s and then stops it. Safe to call when the worker has already ended. #>
  param([Parameter(Mandatory)]$Session)
  New-Item -ItemType File -Force -Path (Join-Path $Session.Sandbox.Control 'stop.flag') | Out-Null
  if (-not $Session.Process.WaitForExit(20000)) { Stop-Process -Id $Session.Process.Id -Force -ErrorAction SilentlyContinue }
}

function Get-FoundryPackageRegistrationOrder {
  <# The installed packages that must be registered for an account before -Package: its dependencies first, recursively. Each
     dependency is the administrator's installed package of that name with the highest version that meets the minimum. A
     framework has no PackageDependency elements, so the XPath query returns nothing for it (no strict-mode property errors). #>
  param([Parameter(Mandatory)]$Package, [hashtable]$Seen = @{})
  $manifest = Get-AppxPackageManifest $Package
  $xpath = "/*[local-name()='Package']/*[local-name()='Dependencies']/*[local-name()='PackageDependency']"
  foreach ($node in @($manifest.SelectNodes($xpath))) {
    $dependencyName = $node.GetAttribute('Name')
    $minimum = $node.GetAttribute('MinVersion')
    $candidate = Get-AppxPackage -Name $dependencyName |
      Where-Object { [version]$_.Version -ge [version]$minimum } |
      Sort-Object { [version]$_.Version } -Descending | Select-Object -First 1
    if (-not $candidate) { throw "Dependency $dependencyName $minimum or newer is not installed for the administrator." }
    if ($Seen.ContainsKey($candidate.PackageFullName)) { continue }
    $Seen[$candidate.PackageFullName] = $true
    Get-FoundryPackageRegistrationOrder -Package $candidate -Seen $Seen
    $candidate
  }
}

function Register-FoundryPackageForAccount {
  <# Registers the installed package named by -AppUserModelId (<PackageFamilyName>!App) and its dependencies for the account of
     -Session, from their installed folders, dependencies first. Nothing is copied. Returns @{ Ok; Registered = @(full names this
     call registered, in order); Error }. It does not throw when the account's registration fails, so the caller can remove what
     was registered. Throws before any change when a dependency is missing for the administrator. #>
  param([Parameter(Mandatory)][string]$AppUserModelId, [Parameter(Mandatory)]$Session)
  $family = $AppUserModelId.Split('!')[0]
  $app = Get-AppxPackage | Where-Object { $_.PackageFamilyName -eq $family } | Select-Object -First 1
  if (-not $app) { throw "No package in family $family is installed for the administrator." }
  $packages = [Collections.Generic.List[object]]::new()
  foreach ($package in @(Get-FoundryPackageRegistrationOrder -Package $app)) { $packages.Add($package) }
  $packages.Add($app)
  $items = @($packages | ForEach-Object {
      [ordered]@{ name = $_.Name; fullName = $_.PackageFullName; manifest = (Join-Path $_.InstallLocation 'AppxManifest.xml') }
    })
  $plan = Join-Path $Session.Sandbox.Control 'register-plan.json'
  [IO.File]::WriteAllText($plan, (ConvertTo-Json -InputObject ([ordered]@{ items = $items }) -Depth 4), [Text.UTF8Encoding]::new($false))
  $result = Join-Path $Session.Sandbox.Results 'register.json'
  $script = @'
$ErrorActionPreference = 'Stop'
$registered = @()
$failure = $null
try {
  foreach ($item in @((Get-Content -Raw -LiteralPath '__PLAN__' | ConvertFrom-Json).items)) {
    if (@(Get-AppxPackage -Name $item.name | Where-Object { $_.PackageFullName -eq $item.fullName }).Count) { continue }
    Add-AppxPackage -DisableDevelopmentMode -Register $item.manifest
    if (-not @(Get-AppxPackage -Name $item.name | Where-Object { $_.PackageFullName -eq $item.fullName }).Count) {
      throw "$($item.fullName) is not registered after Add-AppxPackage"
    }
    $registered += $item.fullName
  }
} catch { $failure = $_.Exception.Message }
[pscustomobject]@{ ok = ($null -eq $failure); user = $env:USERNAME; registered = @($registered); error = $failure } |
  ConvertTo-Json -Depth 3 | Set-Content -LiteralPath '__RESULT__' -Encoding utf8
'@
  $text = $script.Replace('__PLAN__', $plan).Replace('__RESULT__', $result)
  $job = Invoke-FoundryAccountJob -Session $Session -Name 'register' -Text $text -TimeoutSeconds 900
  $answer = if (Test-Path -LiteralPath $result) { Get-Content -Raw -LiteralPath $result | ConvertFrom-Json } else { $null }
  $failureText = if (-not $job.ok) { $job.error } elseif ($answer) { $answer.error } else { 'the account wrote no result' }
  $registeredNames = if ($answer) { @($answer.registered | Where-Object { $_ }) } else { @() }
  [pscustomobject]@{ Ok = [bool]($job.ok -and $answer -and $answer.ok); Registered = $registeredNames; Error = $failureText }
}

function Unregister-FoundryPackageForAccount {
  <# Removes, for the account of -Session, the packages that Register-FoundryPackageForAccount registered, the app first. Returns
     @{ Ok; Removed = @(full names removed); Kept = @({ fullName; error } for frameworks still in use); Error }. The app's removal
     must succeed (Ok is false otherwise); a kept framework is recorded and goes with the account's profile. Packages the account had
     before are left alone. #>
  param($Registration, [Parameter(Mandatory)]$Session)
  $names = @($Registration.Registered | Where-Object { $_ })
  if (-not $names.Count) { return [pscustomobject]@{ Ok = $true; Removed = @(); Kept = @(); Error = $null } }
  [array]::Reverse($names)
  $plan = Join-Path $Session.Sandbox.Control 'unregister-plan.json'
  [IO.File]::WriteAllText($plan, (ConvertTo-Json -InputObject ([ordered]@{ fullNames = $names }) -Depth 3), [Text.UTF8Encoding]::new($false))
  $result = Join-Path $Session.Sandbox.Results 'unregister.json'
  $script = @'
$ErrorActionPreference = 'Stop'
$removed = @()
$kept = @()
$failure = $null
try {
  $names = @((Get-Content -Raw -LiteralPath '__PLAN__' | ConvertFrom-Json).fullNames)
  for ($i = 0; $i -lt $names.Count; $i++) {
    try {
      Remove-AppxPackage -Package $names[$i]
      $removed += $names[$i]
    } catch {
      # The first name is the app: its removal must succeed. A framework that is still in use is kept, and the account's
      # profile removal takes its registration with it; the caller records it.
      if ($i -eq 0) { throw }
      $kept += [pscustomobject]@{ fullName = $names[$i]; error = $_.Exception.Message }
    }
  }
} catch { $failure = $_.Exception.Message }
[pscustomobject]@{ ok = ($null -eq $failure); user = $env:USERNAME; removed = @($removed); kept = @($kept); error = $failure } |
  ConvertTo-Json -Depth 4 | Set-Content -LiteralPath '__RESULT__' -Encoding utf8
'@
  $text = $script.Replace('__PLAN__', $plan).Replace('__RESULT__', $result)
  $job = Invoke-FoundryAccountJob -Session $Session -Name 'unregister' -Text $text -TimeoutSeconds 900
  $answer = if (Test-Path -LiteralPath $result) { Get-Content -Raw -LiteralPath $result | ConvertFrom-Json } else { $null }
  $failureText = if (-not $job.ok) { $job.error } elseif ($answer) { $answer.error } else { 'the account wrote no result' }
  $removedNames = if ($answer) { @($answer.removed | Where-Object { $_ }) } else { @() }
  $keptItems = if ($answer) { @($answer.kept | Where-Object { $_ }) } else { @() }
  [pscustomobject]@{ Ok = [bool]($job.ok -and $answer -and $answer.ok); Removed = $removedNames; Kept = $keptItems; Error = $failureText }
}

function Invoke-FoundryPackageActivation {
  <# Starts the package's app in the account's worker session and returns @{ Method; Attempts }. Two routes are tried in order:
     IApplicationActivationManager::ActivateApplication, the interface the shell uses for app user model ids, and then
     Invoke-CommandInDesktopPackage. On GitHub's runner both fail for the worker, which has no interactive logon session:
     shell:AppsFolder gave "Access is denied" (run 51641904447), ActivateApplication gave 0x80070520 "A specified logon session
     does not exist" (run 51645591849). The caller finds the app's process by its executable path and owner, as Start-FoundryApp
     does. #>
  param([Parameter(Mandatory)][string]$AppUserModelId, [Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)]$Session)
  $family, $appId = $AppUserModelId.Split('!')
  $text = @'
$ErrorActionPreference = 'Stop'
$attempts = @()
$method = $null
if (-not ('FoundryActivation' -as [type])) {
  Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
[ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IFoundryApplicationActivationManager {
  [PreserveSig]
  int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId, [MarshalAs(UnmanagedType.LPWStr)] string arguments, int options, out uint processId);
}
[ComImport, Guid("45ba127d-10a8-46ea-8ab7-56ea9078943c")]
public class FoundryApplicationActivationManager { }
public static class FoundryActivation {
  public static uint Activate(string appUserModelId) {
    var manager = (IFoundryApplicationActivationManager)new FoundryApplicationActivationManager();
    uint processId;
    Marshal.ThrowExceptionForHR(manager.ActivateApplication(appUserModelId, null, 0, out processId));
    return processId;
  }
}
"@
}
try {
  [void][FoundryActivation]::Activate('__AUMID__')
  $method = 'IApplicationActivationManager'
} catch { $attempts += "IApplicationActivationManager: $($_.Exception.Message)" }
if (-not $method) {
  try {
    Invoke-CommandInDesktopPackage -PackageFamilyName '__FAMILY__' -AppId '__APPID__' -Command '__EXE__'
    $method = 'Invoke-CommandInDesktopPackage'
  } catch { $attempts += "Invoke-CommandInDesktopPackage: $($_.Exception.Message)" }
}
[pscustomobject]@{ method = $method; attempts = @($attempts) } | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath '__RESULT__' -Encoding utf8
if (-not $method) { throw ($attempts -join '; ') }
'@
  $result = Join-Path $Session.Sandbox.Results 'activation.json'
  $text = $text.Replace('__AUMID__', $AppUserModelId).Replace('__FAMILY__', $family).Replace('__APPID__', $appId).Replace('__EXE__', $Exe).Replace('__RESULT__', $result)
  $job = Invoke-FoundryAccountJob -Session $Session -Name 'activate' -Text $text -TimeoutSeconds 180
  $answer = if (Test-Path -LiteralPath $result) { Get-Content -Raw -LiteralPath $result | ConvertFrom-Json } else { $null }
  if (-not $job.ok) { throw "Activating $AppUserModelId as $($Session.Account.Name) failed: $($job.error)" }
  [pscustomobject]@{ Method = $answer.method; Attempts = @($answer.attempts | Where-Object { $_ }) }
}

Export-ModuleMember -Function Assert-FoundryElevated, New-FoundryStandardAccount, Grant-FoundryAccountFolder, New-FoundryAccountWorkspace, Get-FoundryProcessUser, Remove-FoundryStandardAccount, New-FoundryAccountSandbox, Start-FoundryAccountSession, Invoke-FoundryAccountJob, Stop-FoundryAccountSession, Get-FoundryPackageRegistrationOrder, Register-FoundryPackageForAccount, Unregister-FoundryPackageForAccount, Invoke-FoundryPackageActivation
