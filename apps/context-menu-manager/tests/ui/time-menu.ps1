<#
Proves that the installed app finds the add-on that slows a right-click menu, and changes no setting while doing so.

Registers four test add-ons for a made-up ".wfslowtest" file type (per user, removed at the end), sets each one's delay
from outside the app, and only then runs the real app. "Slow" means a delay of 100 ms or more. The last scenario never
finishes within the app's one-minute limit. Then it times a real .txt file. The timing helper is a second process of the
app's own exe; an earlier helper exe was missing from the package, which install and launch tests did not notice.

Usage: powershell -File time-menu.ps1 -Exe <ContextMenuManager.App.exe> [-AppUserModelId <PackageFamilyName>!App]
#>
param([Parameter(Mandatory)][string]$Exe, [string]$AppUserModelId = '', [string]$Out = '',
  [string]$Scenarios = '700,0,250,0;0,400,0,150;0,0,0,0;0,0,0,120;90,1000,0,0;0,0,15000,0')
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '..\..\..\..\tools\uitest\FoundryUi.psm1') -Force
$fixtures = Join-Path $PSScriptRoot '..\ContextMenuManager.Tests\Fixtures'
$fixture = Join-Path $fixtures 'fixture.ps1'
$blocked = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked'
function Get-Blocked { $key = Get-Item -LiteralPath $blocked -ErrorAction SilentlyContinue; if ($key) { @($key.GetValueNames() | Sort-Object) -join ' ' } else { 'no key' } }
$folder = Join-Path ([IO.Path]::GetTempPath()) ('explorer-doctor-' + [guid]::NewGuid())
New-Item -ItemType Directory $folder | Out-Null
$dll = Join-Path $folder 'SlowMenuHandler.dll'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:library "/out:$dll" (Join-Path $fixtures 'SlowMenuHandler.cs.txt')
if ($LASTEXITCODE) { throw 'The test add-ons did not compile.' }
$sample = Join-Path $folder 'sample.wfslowtest'; $text = Join-Path $folder 'sample.txt'
Set-Content -LiteralPath $sample, $text -Value 'sample'
$names = 'A', 'B', 'C', 'D'; $found = 0; $missed = 0; $falseAlarms = 0; $quiet = 0; $worst = 0
$before = Get-Blocked; $changed = $false; $app = $null
function Get-Report([string]$file) {
  Set-FoundryValue $app FileToTime $file
  Invoke-FoundryButton $app TimeMenu
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while ((Get-FoundryValue $app Status) -notmatch 'No setting was changed') {
    if ((Get-Blocked) -ne $before) { $script:changed = $true }
    if ($clock.Elapsed.TotalSeconds -gt 400) { throw 'The app did not finish timing.' }
    Start-Sleep -Milliseconds 50
  }
  if ((Get-Blocked) -ne $before) { $script:changed = $true }
  $script:seconds = [math]::Round($clock.Elapsed.TotalSeconds, 1)
  Get-FoundryValue $app Output
}
try {
  & $fixture -Action install -Dll $dll
  $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  Maximize-FoundryWindow $app
  foreach ($scenario in $Scenarios -split ';') {
    & $fixture -Action set -DelaysMs $scenario
    # A new run clears the report first, so the old status must not count as finished.
    Set-FoundryValue $app Query ([guid]::NewGuid().ToString('N'))
    $report = Get-Report $sample
    $delays = @($scenario -split ',' | ForEach-Object { [int]$_ })
    $line = for ($i = 0; $i -lt 4; $i++) {
      $hit = [regex]::Match($report, "(?:Adds about (\d+) ms|(Hangs)): WfFixture$($names[$i])\b")
      $slow = $delays[$i] -ge 100
      if ($slow -and $hit.Success) { $found++ } elseif ($slow) { $missed++ } elseif ($hit.Success) { $falseAlarms++ } else { $quiet++ }
      $said = if ($hit.Groups[2].Success) { 'hangs' } elseif ($hit.Success) { $ms = [int]$hit.Groups[1].Value; $worst = [math]::Max($worst, [math]::Abs($ms - $delays[$i])); "$ms ms" } else { 'not slow' }
      "$($names[$i]) $($delays[$i]) -> $said"
    }
    Write-Output "$($line -join '; ') ($seconds s)"
    if ($report -match 'WfFixture[^\r\n]*could not be loaded') { Write-Output $report; throw 'A test add-on did not load, so nothing was measured.' }
  }
  Write-Output "slow found: $found; missed: $missed; false alarms: $falseAlarms; correctly not flagged: $quiet; largest error: $worst ms"
  Set-FoundryValue $app Query ([guid]::NewGuid().ToString('N'))
  $report = Get-Report $text
  Write-Output "real .txt file ($seconds s):"; Write-Output $report
  Write-Output "settings of turned-off add-ons changed: $changed"
  if ($Out) { New-Item -ItemType Directory -Force $Out | Out-Null; Save-FoundryWindowImage $app (Join-Path $Out 'time-menu.png') }
  $issues = @(Get-FoundryAccessibilityIssues $app)
  Write-Output "controls without a name: $($issues.Count)"
  Invoke-FoundryButton $app OpenApps
  $settings = $null
  for ($i = 0; $i -lt 40 -and -not $settings; $i++) { Start-Sleep -Milliseconds 250; $settings = Get-Process SystemSettings -ErrorAction SilentlyContinue }
  Write-Output "Installed apps opens Windows Settings: $([bool]$settings); app status: $(Get-FoundryValue $app Status)"
  if ($missed -or $falseAlarms) { throw 'The report does not match the delays that were set.' }
  if ($worst -gt 60) { throw "An estimate was $worst ms off." }
  if ([int][regex]::Match("$report", '(\d+) legacy add-ons apply').Groups[1].Value -eq 0) { throw 'No add-on applies to a .txt file here.' }
  if ($changed) { throw 'Timing changed which add-ons are turned off.' }
  if ($issues.Count) { throw 'A control has no name for screen readers.' }
} finally {
  if ($app) { Stop-FoundryApp $app }
  & $fixture -Action remove
  Remove-Item -LiteralPath $folder -Recurse -Force -ErrorAction SilentlyContinue
}
