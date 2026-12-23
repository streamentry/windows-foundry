<#
Proves that the app changes the real per-user registry, not a private copy inside its MSIX package.

"Turn off" and "Turn back on" only matter if File Explorer sees them. This drive writes one Blocked entry for a made-up
add-on id, with the marker the app gives its own entries, from outside the app. It then asks the app to turn it back on
and checks, again from outside, that the entry is gone. An entry of another program must stay.

Usage: powershell -File turn-back-on.ps1 -Exe <ContextMenuManager.App.exe> [-AppUserModelId <PackageFamilyName>!App]
#>
param([Parameter(Mandatory)][string]$Exe, [string]$AppUserModelId = '', [string]$Out = '')
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\FoundryUi.psm1') -Force
$path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked'
$own = '{' + [guid]::NewGuid() + '}'; $other = '{' + [guid]::NewGuid() + '}'
function Test-Entry([string]$name) { $null -ne (Get-ItemProperty -Path $path).PSObject.Properties[$name] }
if (-not (Test-Path $path)) { New-Item -Path $path -Force | Out-Null }
New-ItemProperty -Path $path -Name $own -Value 'Explorer Doctor: turned off by user' | Out-Null
New-ItemProperty -Path $path -Name $other -Value 'another program' | Out-Null
$app = $null
try {
  $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  Maximize-FoundryWindow $app
  Invoke-FoundryButton $app TurnOn
  Start-Sleep -Seconds 3
  $removed = -not (Test-Entry $own); $kept = Test-Entry $other
  Write-Output "own entry removed from the real registry: $removed; other program's entry kept: $kept"
  if (-not $removed) { throw 'The app reported a change that File Explorer cannot see: its registry writes are private to the package.' }
  if (-not $kept) { throw 'The app removed an entry it did not create.' }
} finally {
  if ($app) { Stop-FoundryApp $app }
  foreach ($name in $own, $other) { Remove-ItemProperty -Path $path -Name $name -ErrorAction SilentlyContinue }
}
