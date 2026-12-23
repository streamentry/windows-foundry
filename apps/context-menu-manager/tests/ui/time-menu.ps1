<#
Proves that the installed app can time a right-click menu. The timing helper is a second process of the app's own exe;
an earlier helper exe was missing from the Native AOT package, which install and launch tests did not notice.

Usage: powershell -File time-menu.ps1 -Exe <ContextMenuManager.App.exe> [-AppUserModelId <PackageFamilyName>!App]
#>
param([Parameter(Mandatory)][string]$Exe, [string]$AppUserModelId = '', [string]$Out = '')
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\FoundryUi.psm1') -Force
$file = Join-Path ([IO.Path]::GetTempPath()) ("explorer-doctor-" + [guid]::NewGuid() + ".txt")
Set-Content -LiteralPath $file -Value 'sample'
$app = $null
try {
  $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  Maximize-FoundryWindow $app
  Set-FoundryValue $app FileToTime $file
  Invoke-FoundryButton $app TimeMenu
  $report = Wait-FoundryText $app Output 'Right-click menu for .+: \d+ ms' -TimeoutMs 180000
  Write-Output "report: $(("$report" -split "`r?`n")[0])"
} catch {
  if ($app) { Write-Output "status: $((Find-FoundryElement $app Status).Current.Name)" }
  throw
} finally {
  if ($app) { Stop-FoundryApp $app }
  Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue
}
