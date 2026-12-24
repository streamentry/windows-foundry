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
  $chars = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'.ToCharArray()
  $password = -join (1..24 | ForEach-Object { $chars[[Security.Cryptography.RandomNumberGenerator]::GetInt32($chars.Length)] })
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

function New-FoundryAccountSandbox {
  <# Makes <ProgramData>\<Prefix>-<Tag> with three folders and gives the account rights to them: work (modify; a drive's inbox
     lives here), results (modify; the account writes the result of each command here) and control (read; the administrator
     writes the plans here). Nothing is copied: a package installed for the administrator runs from its own folder, which the
     account can read. Returns @{ Root; Work; Results; Control }. -Tag is eight lowercase hex digits. #>
  param([Parameter(Mandatory)][string]$Tag, [Parameter(Mandatory)][string]$Account, [string]$Prefix = 'FoundryUi')
  if ($Tag -notmatch '^[0-9a-f]{8}$') { throw "The tag must be eight lowercase hex digits: $Tag" }
  $root = Join-Path $env:ProgramData "$Prefix-$Tag"
  $sandbox = [pscustomobject]@{
    Root = $root
    Work = (Join-Path $root 'work')
    Results = (Join-Path $root 'results')
    Control = (Join-Path $root 'control')
  }
  New-Item -ItemType Directory -Force -Path $sandbox.Work, $sandbox.Results, $sandbox.Control | Out-Null
  Grant-FoundryAccountFolder -Path $sandbox.Work -Account $Account -Access Modify
  Grant-FoundryAccountFolder -Path $sandbox.Results -Account $Account -Access Modify
  Grant-FoundryAccountFolder -Path $sandbox.Control -Account $Account -Access Read
  $sandbox
}

function Invoke-FoundryAccountScript {
  <# Runs a PowerShell script as the standard account, in a logon session of that account, and waits up to -TimeoutSeconds.
     The text is saved as <Sandbox.Control>\<Name>.ps1, a folder the account can read, and run with -File, so the command line
     stays short. Returns the exit code. The script's working directory is the sandbox's work folder.
     Why not an encoded command or a window style: on GitHub's runner, a long -EncodedCommand and -WindowStyle Hidden each
     failed to start as the account (MSIX run 51633337454, 51635359928); a short command in both forms started (probe run
     51637359382). #>
  param([Parameter(Mandatory)]$Account, [Parameter(Mandatory)][string]$Name, [Parameter(Mandatory)][string]$Text,
    [Parameter(Mandatory)]$Sandbox, [int]$TimeoutSeconds = 600)
  $path = Join-Path $Sandbox.Control "$Name.ps1"
  Set-Content -LiteralPath $path -Value $Text -Encoding utf8
  try {
    $process = Start-Process -FilePath 'powershell.exe' -ArgumentList "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$path`"" `
      -Credential $Account.Credential -WorkingDirectory $Sandbox.Work -PassThru
  } catch {
    throw "Could not start powershell.exe as $($Account.Name) ($($_.Exception.GetType().FullName), HResult $($_.Exception.HResult)): $($_.Exception.Message)"
  }
  if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
    Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    throw "The script $Name did not finish as $($Account.Name) within $TimeoutSeconds s."
  }
  $process.ExitCode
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
  <# Registers the installed package named by -AppUserModelId (<PackageFamilyName>!App) and its dependencies for the standard
     account, from their installed folders, so the account can start the app by its app user model id. Nothing is copied.
     Returns @{ Ok; Registered = @(full names this call registered, in order); Error }. It does not throw when the account's
     registration fails, so the caller can remove what was registered. Throws before any change when a dependency is missing. #>
  param([Parameter(Mandatory)][string]$AppUserModelId, [Parameter(Mandatory)]$Account, [Parameter(Mandatory)]$Sandbox)
  $family = $AppUserModelId.Split('!')[0]
  $app = Get-AppxPackage | Where-Object { $_.PackageFamilyName -eq $family } | Select-Object -First 1
  if (-not $app) { throw "No package in family $family is installed for the administrator." }
  $packages = [Collections.Generic.List[object]]::new()
  foreach ($package in @(Get-FoundryPackageRegistrationOrder -Package $app)) { $packages.Add($package) }
  $packages.Add($app)
  $items = @($packages | ForEach-Object {
      [ordered]@{ name = $_.Name; fullName = $_.PackageFullName; manifest = (Join-Path $_.InstallLocation 'AppxManifest.xml') }
    })
  $plan = Join-Path $Sandbox.Control 'register-plan.json'
  [IO.File]::WriteAllText($plan, (ConvertTo-Json -InputObject ([ordered]@{ items = $items }) -Depth 4), [Text.UTF8Encoding]::new($false))
  $result = Join-Path $Sandbox.Results 'register.json'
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
exit ([int]($null -ne $failure))
'@
  $command = $script.Replace('__PLAN__', $plan).Replace('__RESULT__', $result)
  $exit = Invoke-FoundryAccountScript -Account $Account -Name 'register' -Text $command -Sandbox $Sandbox
  if (-not (Test-Path -LiteralPath $result)) {
    return [pscustomobject]@{ Ok = $false; Registered = @(); Error = "the account's script wrote no result (exit $exit)" }
  }
  $answer = Get-Content -Raw -LiteralPath $result | ConvertFrom-Json
  [pscustomobject]@{ Ok = [bool]$answer.ok; Registered = @($answer.registered | Where-Object { $_ }); Error = $answer.error }
}

function Unregister-FoundryPackageForAccount {
  <# Removes, for the standard account, the packages that Register-FoundryPackageForAccount registered, the app first. Returns
     @{ Ok; Removed = @(full names removed); Error }. Packages that were registered for the account before are left alone. #>
  param($Registration, [Parameter(Mandatory)]$Account, [Parameter(Mandatory)]$Sandbox)
  $names = @($Registration.Registered | Where-Object { $_ })
  if (-not $names.Count) { return [pscustomobject]@{ Ok = $true; Removed = @(); Error = $null } }
  [array]::Reverse($names)
  $plan = Join-Path $Sandbox.Control 'unregister-plan.json'
  [IO.File]::WriteAllText($plan, (ConvertTo-Json -InputObject ([ordered]@{ fullNames = $names }) -Depth 3), [Text.UTF8Encoding]::new($false))
  $result = Join-Path $Sandbox.Results 'unregister.json'
  $script = @'
$ErrorActionPreference = 'Stop'
$removed = @()
$failure = $null
try {
  foreach ($fullName in @((Get-Content -Raw -LiteralPath '__PLAN__' | ConvertFrom-Json).fullNames)) {
    Remove-AppxPackage -Package $fullName
    if (@(Get-AppxPackage | Where-Object { $_.PackageFullName -eq $fullName }).Count) { throw "$fullName is still registered after Remove-AppxPackage" }
    $removed += $fullName
  }
} catch { $failure = $_.Exception.Message }
[pscustomobject]@{ ok = ($null -eq $failure); user = $env:USERNAME; removed = @($removed); error = $failure } |
  ConvertTo-Json -Depth 3 | Set-Content -LiteralPath '__RESULT__' -Encoding utf8
exit ([int]($null -ne $failure))
'@
  $command = $script.Replace('__PLAN__', $plan).Replace('__RESULT__', $result)
  $exit = Invoke-FoundryAccountScript -Account $Account -Name 'unregister' -Text $command -Sandbox $Sandbox
  if (-not (Test-Path -LiteralPath $result)) {
    return [pscustomobject]@{ Ok = $false; Removed = @(); Error = "the account's script wrote no result (exit $exit)" }
  }
  $answer = Get-Content -Raw -LiteralPath $result | ConvertFrom-Json
  [pscustomobject]@{ Ok = [bool]$answer.ok; Removed = @($answer.removed | Where-Object { $_ }); Error = $answer.error }
}

Export-ModuleMember -Function Assert-FoundryElevated, New-FoundryStandardAccount, Grant-FoundryAccountFolder, New-FoundryAccountWorkspace, Get-FoundryProcessUser, Remove-FoundryStandardAccount, New-FoundryAccountSandbox, Invoke-FoundryAccountScript, Get-FoundryPackageRegistrationOrder, Register-FoundryPackageForAccount, Unregister-FoundryPackageForAccount
