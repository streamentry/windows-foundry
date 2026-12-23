# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=desktop-organizer -f drive=apps/desktop-organizer/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'desktop-organizer' -Script {
  param($app, $sample)
  $old = New-Item -ItemType Directory "$sample\Old desktop"; $new = New-Item -ItemType Directory "$sample\Desktop"
  $home2 = New-Item -ItemType Directory "$sample\Users\Sam"; $docs = New-Item -ItemType Directory "$home2\Documents"
  $shell = New-Object -ComObject WScript.Shell
  foreach ($n in 'Budget 2026', 'Holiday plan', 'Client list') {
    Set-Content "$docs\$n.txt" "Sample: $n"
    $l = $shell.CreateShortcut("$old\$n.lnk"); $l.TargetPath = "C:\Users\OldSam\Documents\$n.txt"; $l.Save()
  }
  Set-FoundryValue $app Source $old.FullName; Set-FoundryValue $app Destination $new.FullName
  Set-FoundryValue $app OldHome 'C:\Users\OldSam'; Set-FoundryValue $app NewHome $home2.FullName
  Invoke-FoundryButton $app Preview; Start-Sleep 4
}
