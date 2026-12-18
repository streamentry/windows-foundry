param([ValidateSet('install', 'remove', 'set')][string]$Action, [string]$Dll, [string]$DelaysMs)
# Per-user test fixture for Explorer Doctor: four handlers for the made-up ".wfslowtest" type.
# install: registers them (HKCU only). set: sets each handler's delay. remove: deletes every key this script made.
$ErrorActionPreference = 'Stop'
$C = 'HKCU:\Software\Classes'
$ids = 1..4 | ForEach-Object { '{6F1B4C2A-3D5E-4B7A-9C11-57A1E0F0D00' + $_ + '}' }
$names = 'A', 'B', 'C', 'D'
switch ($Action) {
  'install' {
    for ($i = 0; $i -lt 4; $i++) {
      $g = $ids[$i]; $ip = "$C\CLSID\$g\InprocServer32"
      New-Item $ip -Force | Out-Null; Set-Item "$C\CLSID\$g" "Windows Foundry fixture $($names[$i])"; Set-Item $ip 'mscoree.dll'
      @{ ThreadingModel = 'Apartment'; Class = "WfFixture.Fixture$($names[$i])"; Assembly = 'SlowMenuHandler, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null'; RuntimeVersion = 'v4.0.30319'; CodeBase = 'file:///' + $Dll.Replace('\', '/') }.GetEnumerator() |
        ForEach-Object { New-ItemProperty $ip $_.Key -Value $_.Value -Force | Out-Null }
      New-Item "$C\wfslowtest_file\shellex\ContextMenuHandlers\WfFixture$($names[$i])" -Force | Out-Null
      Set-Item "$C\wfslowtest_file\shellex\ContextMenuHandlers\WfFixture$($names[$i])" $g
    }
    New-Item "$C\.wfslowtest" -Force | Out-Null; Set-Item "$C\.wfslowtest" 'wfslowtest_file'
    # remove the single-handler registration from the first spike
    if (Test-Path "$C\wfslowtest_file\shellex\ContextMenuHandlers\WfSlow") { Remove-Item "$C\wfslowtest_file\shellex\ContextMenuHandlers\WfSlow" -Recurse }
  }
  'set' { for ($i = 0; $i -lt 4; $i++) { $k = "HKCU:\Software\WindowsFoundryFixture\$($ids[$i])"; New-Item $k -Force | Out-Null; New-ItemProperty $k DelayMs -PropertyType DWord -Value ([int]($DelaysMs -split ',')[$i]) -Force | Out-Null } }
  'remove' {
    foreach ($g in $ids) { if (Test-Path "$C\CLSID\$g") { Remove-Item "$C\CLSID\$g" -Recurse } }
    foreach ($k in "$C\wfslowtest_file", "$C\.wfslowtest", 'HKCU:\Software\WindowsFoundryFixture') { if (Test-Path $k) { Remove-Item $k -Recurse } }
    $B = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked'
    foreach ($g in $ids) { if ((Get-ItemProperty $B -ErrorAction SilentlyContinue).$g) { Remove-ItemProperty $B $g } }
  }
}
