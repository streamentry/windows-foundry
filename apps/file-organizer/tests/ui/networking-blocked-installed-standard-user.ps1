<#
Release checklist item 3.1 on the installed package, as a standard user (docs/releases/file-organizer.md): networking blocked
before launch, with every launch of the installed x64 test package made by a temporary standard (non-administrator) local
account. The checks and the flow are in networking-blocked.ps1, which this file calls with -StandardUser -AppUserModelId in
its own PowerShell, so that exit code is kept.
tools/msix-smoke.ps1 -Drive calls this file with -Exe <installed exe>, -AppUserModelId <PackageFamilyName>!App and -Out
<folder>; the msix-package.yml workflow's drive input runs it.

Usage: pwsh -File networking-blocked-installed-standard-user.ps1 -Exe <installed exe> -AppUserModelId <PackageFamilyName>!App [-Invoices 6] [-Out <folder>]
Needs an elevated session. The summary is written to <Out>\networking-blocked.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [Parameter(Mandatory)][string]$AppUserModelId,
  [int]$Invoices = 6,
  [string]$Out = (Join-Path (Get-Location).Path 'ui-capture\file-organizer\drive')
)
$ErrorActionPreference = 'Stop'
pwsh -NoProfile -File (Join-Path $PSScriptRoot 'networking-blocked.ps1') -Exe $Exe -AppUserModelId $AppUserModelId -StandardUser -Invoices $Invoices -Out $Out
exit $LASTEXITCODE
