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

Export-ModuleMember -Function Assert-FoundryElevated, New-FoundryStandardAccount, Grant-FoundryAccountFolder, New-FoundryAccountWorkspace, Get-FoundryProcessUser, Remove-FoundryStandardAccount
