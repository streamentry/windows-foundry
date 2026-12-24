<#
Proves that the installed app can time a right-click menu. The timing helper is a second process of the app's own exe;
an earlier helper exe was missing from the Native AOT package, which install and launch tests did not notice.

While it times, the app must turn add-ons off in the real registry, where File Explorer looks, also on a PC where the
Blocked key does not exist yet. This drive watches for that from outside the app and checks that nothing is left.

Usage: powershell -File time-menu.ps1 -Exe <ContextMenuManager.App.exe> [-AppUserModelId <PackageFamilyName>!App]
#>
param([Parameter(Mandatory)][string]$Exe, [string]$AppUserModelId = '', [string]$Out = '')
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\FoundryUi.psm1') -Force
$blocked = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked'
function Get-TestEntries {
  $key = Get-Item -LiteralPath $blocked -ErrorAction SilentlyContinue
  if ($key) { @($key.GetValueNames() | Where-Object { "$($key.GetValue($_))" -like 'Explorer Doctor timing test*' }) }
}
$file = Join-Path ([IO.Path]::GetTempPath()) ("explorer-doctor-" + [guid]::NewGuid() + ".txt")
Set-Content -LiteralPath $file -Value 'sample'
$app = $null
try {
  $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  Maximize-FoundryWindow $app
  Set-FoundryValue $app FileToTime $file
  $existed = Test-Path $blocked; $seen = $false
  Invoke-FoundryButton $app TimeMenu
  for ($i = 0; $i -lt 1200 -and -not $seen; $i++) {
    $seen = @(Get-TestEntries).Count -gt 0
    if (-not $seen -and (Find-FoundryElement $app Status).Current.Name -match 'Nothing was left changed') { break }
    Start-Sleep -Milliseconds 50
  }
  $report = Wait-FoundryText $app Output 'Right-click menu for .+: \d+ ms' -TimeoutMs 180000
  Write-Output "report: $(("$report" -split "`r?`n")[0])"
  $addOns = [int][regex]::Match("$report", '(\d+) legacy add-ons apply').Groups[1].Value
  $left = @(Get-TestEntries).Count
  Write-Output "add-ons timed: $addOns; Blocked key existed before: $existed; turned off in the real registry while timing: $seen; left behind: $left"
  if ($addOns -eq 0) { throw 'No add-on applies on this PC, so turning one off was not tested.' }
  if (-not $seen) { throw 'The app turned add-ons off where File Explorer cannot see it: its registry writes are private to the package.' }
  if ($left) { throw 'The timing left add-ons turned off.' }
} catch {
  if ($app) { Write-Output "status: $((Find-FoundryElement $app Status).Current.Name)" }
  throw
} finally {
  if ($app) { Stop-FoundryApp $app }
  Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue
}
