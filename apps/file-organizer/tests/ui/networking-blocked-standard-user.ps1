<#
Release checklist item 3.1, standard-user variant (docs/releases/file-organizer.md): networking blocked before launch, with
every launch run by a temporary standard (non-administrator) local account. The checks and the flow are in
networking-blocked.ps1, which this file calls with -StandardUser in its own PowerShell, so that exit code is kept.
ui-capture.yml passes a drive only -Exe, so this file is the drive it can call.

Usage: powershell -File networking-blocked-standard-user.ps1 -Exe <FileOrganizer.App.exe> [-Invoices 6] [-Out <folder>]
Needs an elevated session. The summary is written to <Out>\networking-blocked.json. The default <Out> is
ui-capture\file-organizer\drive under the current folder, which ui-capture.yml uploads with the other capture files.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [int]$Invoices = 6,
  [string]$Out = (Join-Path (Get-Location).Path 'ui-capture\file-organizer\drive')
)
$ErrorActionPreference = 'Stop'
pwsh -NoProfile -File (Join-Path $PSScriptRoot 'networking-blocked.ps1') -Exe $Exe -StandardUser -Invoices $Invoices -Out $Out
exit $LASTEXITCODE
