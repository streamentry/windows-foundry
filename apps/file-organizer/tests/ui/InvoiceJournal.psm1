# Where Invoice Inbox keeps its move journal, for the UI drives that kill the app mid-batch (kill-mid-batch.ps1 and
# kill-mid-filing.ps1). The journal folder is named by the SHA-256 of the inbox path in upper case.
# An app installed from an MSIX package may write %LOCALAPPDATA% through its package's LocalCache (file system
# virtualization), so when a drive is
# given -AppUserModelId both places are searched. A published (unpackaged) exe uses the real %LOCALAPPDATA% only.
Set-StrictMode -Version Latest

function Get-InvoiceJournalRoots {
  <# The folders the app may keep its move journal in. -UserLocalAppData names another local user's %LOCALAPPDATA%
     (a drive that runs the app as a standard user). #>
  param([string]$AppUserModelId = '', [string]$UserLocalAppData = '')
  $localAppData = if ($UserLocalAppData) { $UserLocalAppData } else { [Environment]::GetFolderPath('LocalApplicationData') }
  $roots = @(Join-Path $localAppData 'WindowsFoundry\file-organizer\move-journal')
  if ($AppUserModelId) {
    $packageFamilyName = $AppUserModelId.Split('!')[0]
    $roots += Join-Path $localAppData "Packages\$packageFamilyName\LocalCache\Local\WindowsFoundry\file-organizer\move-journal"
  }
  $roots
}

function Get-InvoiceJournalName {
  <# The journal folder name for one inbox. #>
  param([Parameter(Mandatory)][string]$Inbox)
  $sha = [Security.Cryptography.SHA256]::Create()
  [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Inbox.ToUpperInvariant()))).Replace('-', '')
}

function Find-InvoiceJournal {
  <# The existing journal folder for one inbox under any of the roots, or $null. #>
  param([Parameter(Mandatory)][string[]]$Roots, [Parameter(Mandatory)][string]$Name)
  foreach ($root in $Roots) {
    $candidate = Join-Path $root $Name
    if ([IO.Directory]::Exists($candidate)) { return $candidate }
  }
  $null
}

Export-ModuleMember -Function Get-InvoiceJournalRoots, Get-InvoiceJournalName, Find-InvoiceJournal
