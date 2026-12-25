<#
Release checklist item 3.2 on the installed package, as a standard user (docs/releases/file-organizer.md): outbound traffic
during launch, use and recovery, with every launch of the installed x64 test package made by a temporary standard
(non-administrator) local account. The checks and the flow are in outbound-traffic.ps1, which this file calls with
-StandardUser -AppUserModelId in its own PowerShell, so that exit code is kept.
tools/msix-smoke.ps1 -Drive calls this file with -Exe <installed exe>, -AppUserModelId <PackageFamilyName>!App and -Out
<folder>; the msix-package.yml workflow's drive input runs it.

Usage: pwsh -File outbound-traffic-installed-standard-user.ps1 -Exe <installed exe> -AppUserModelId <PackageFamilyName>!App [-Out <folder>]
Needs an elevated session. The summary is written to <Out>\outbound-traffic-standard-user.json, so this drive and the
administrator's drive can share one output folder.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [Parameter(Mandatory)][string]$AppUserModelId,
  [int]$Invoices = 6,
  [int]$Pdfs = 2,
  [int]$Scans = 2,
  [string]$Out = (Join-Path (Get-Location).Path 'ui-capture\file-organizer\drive')
)
$ErrorActionPreference = 'Stop'
pwsh -NoProfile -File (Join-Path $PSScriptRoot 'outbound-traffic.ps1') -Exe $Exe -AppUserModelId $AppUserModelId -StandardUser -Invoices $Invoices -Pdfs $Pdfs -Scans $Scans -Out $Out
exit $LASTEXITCODE
