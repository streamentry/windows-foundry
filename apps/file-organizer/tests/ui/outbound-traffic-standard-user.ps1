<#
Release checklist item 3.2, standard-user variant (docs/releases/file-organizer.md): outbound traffic during launch, use and
recovery, with every launch run by a temporary standard (non-administrator) local account. The checks and the flow are in
outbound-traffic.ps1, which this file calls with -StandardUser in its own PowerShell, so that exit code is kept.
ui-capture.yml passes a drive only -Exe, so this file is the drive it can call.

Usage: powershell -File outbound-traffic-standard-user.ps1 -Exe <FileOrganizer.App.exe> [-Invoices 6] [-Pdfs 2] [-Scans 2] [-Out <folder>]
Needs an elevated session. The summary is written to <Out>\outbound-traffic-standard-user.json. The default <Out> is
ui-capture\file-organizer\drive under the current folder, which ui-capture.yml uploads with the other capture files.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [int]$Invoices = 6,
  [int]$Pdfs = 2,
  [int]$Scans = 2,
  [string]$Out = (Join-Path (Get-Location).Path 'ui-capture\file-organizer\drive')
)
$ErrorActionPreference = 'Stop'
pwsh -NoProfile -File (Join-Path $PSScriptRoot 'outbound-traffic.ps1') -Exe $Exe -StandardUser -Invoices $Invoices -Pdfs $Pdfs -Scans $Scans -Out $Out
exit $LASTEXITCODE
