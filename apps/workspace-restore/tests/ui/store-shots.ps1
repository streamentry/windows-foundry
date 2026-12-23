# Store screenshot of the real app with synthetic sample data: gh workflow run ui-capture.yml -f slug=workspace-restore -f drive=apps/workspace-restore/tests/ui/store-shots.ps1
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\StoreShots.psm1') -Force
Invoke-StoreShots -Exe $Exe -Slug 'workspace-restore' -Script {
  param($app, $sample)
  $p = New-Item -ItemType Directory "$sample\Website relaunch"; Set-Content "$p\brief.txt" 'Sample brief'; Set-Content "$p\tasks.txt" 'Sample tasks'
  Set-FoundryValue $app ProjectName 'Website relaunch'; Set-FoundryValue $app NextAction 'Send the new home page text to Ada for review'
  Set-FoundryValue $app Resources "$p`n$p\brief.txt`n$p\tasks.txt`n$p\old-logo.png`nhttps://example.com/"
  Invoke-NamedButton $app 'Check resources'; Start-Sleep 3
}
