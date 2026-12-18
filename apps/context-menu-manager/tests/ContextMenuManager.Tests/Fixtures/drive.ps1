param([string]$Exe, [string]$Fixture, [string]$File, [string]$Scenarios, [switch]$TestTurnOff)
# Drives Explorer Doctor through UI Automation for each delay scenario ("A,B,C,D" in ms, separated by ";")
# and scores which fixture handlers it reports as slow against the seeded delays (slow = 100 ms or more).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$U = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.TreeScope]
$B = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked'
$names = 'A', 'B', 'C', 'D'
function ById($id) { for ($i = 0; $i -lt 50; $i++) { $e = $win.FindFirst($T::Descendants, [Windows.Automation.PropertyCondition]::new($U::AutomationIdProperty, $id)); if ($e) { return $e }; Start-Sleep -Milliseconds 200 }; throw "no $id" }
function Invoke-Button($id) { (ById $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Get-Status { (ById 'Status').Current.Name }
function Fixture-Blocks { $p = Get-ItemProperty $B -ErrorAction SilentlyContinue; if (-not $p) { return @() }; @($p.PSObject.Properties | Where-Object { $_.Name -like '{6F1B4C2A-*' } | ForEach-Object { "$($_.Name)=$($_.Value)" }) }

$p = Start-Process $Exe -PassThru
$totals = @{ tp = 0; fp = 0; fn = 0; tn = 0 }
try {
  $win = $null; for ($i = 0; $i -lt 60 -and -not $win; $i++) { Start-Sleep -Milliseconds 300; $win = $U::RootElement.FindFirst($T::Children, [Windows.Automation.PropertyCondition]::new($U::ProcessIdProperty, $p.Id)) }
  (ById 'FileToTime').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($File)
  foreach ($s in $Scenarios -split ';') {
    powershell -NoProfile -ExecutionPolicy Bypass -File $Fixture -Action set -DelaysMs $s
    $sw = [Diagnostics.Stopwatch]::StartNew(); Invoke-Button 'TimeMenu'
    Start-Sleep -Milliseconds 500
    for ($i = 0; $i -lt 900; $i++) { $st = Get-Status; if ((ById 'TimeMenu').Current.IsEnabled -and $st -notmatch '^(Finding|Timing)') { break }; Start-Sleep -Milliseconds 200 }
    $sw.Stop()
    $report = (ById 'Output').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value
    $flagged = @{}; foreach ($m in [regex]::Matches($report, 'Adds about (\d+) ms: WfFixture([A-D])')) { $flagged[$m.Groups[2].Value] = [int]$m.Groups[1].Value }
    $delays = $s -split ',' | ForEach-Object { [int]$_ }
    $line = for ($k = 0; $k -lt 4; $k++) {
      $slow = $delays[$k] -ge 100; $hit = $flagged.ContainsKey($names[$k])
      if ($slow -and $hit) { $totals.tp++ } elseif ($hit) { $totals.fp++ } elseif ($slow) { $totals.fn++ } else { $totals.tn++ }
      "$($names[$k])=$($delays[$k])" + $(if ($hit) { "->found $($flagged[$names[$k]])" } else { '' })
    }
    $leftover = Fixture-Blocks
    "[$s] $([math]::Round($sw.Elapsed.TotalSeconds,1)) s | $($line -join '  ') | left blocked: $($leftover.Count) | $st"
  }
  if ($TestTurnOff) {
    powershell -NoProfile -ExecutionPolicy Bypass -File $Fixture -Action set -DelaysMs '700,0,250,0'
    Invoke-Button 'TimeMenu'; Start-Sleep -Milliseconds 500
    for ($i = 0; $i -lt 900; $i++) { if ((ById 'TimeMenu').Current.IsEnabled -and (Get-Status) -notmatch '^(Finding|Timing)') { break }; Start-Sleep -Milliseconds 200 }
    Invoke-Button 'TurnOff'; Start-Sleep -Milliseconds 500
    "turn off: $(Get-Status) | blocked now: $((Fixture-Blocks) -join ', ')"
    $timer = Join-Path (Split-Path $Exe) 'ContextMenuManager.MenuTimer.exe'
    "menu with it off (ms): $((& $timer $File 4) -join ' ')"
    Invoke-Button 'TurnOn'; Start-Sleep -Milliseconds 500
    "turn back on: $(Get-Status) | blocked now: $((Fixture-Blocks).Count)"
    "menu after turning back on (ms): $((& $timer $File 4) -join ' ')"
  }
  $all = $win.FindAll($T::Descendants, [Windows.Automation.Condition]::TrueCondition)
  "unnamed buttons/edits: " + ((@($all | Where-Object { $_.Current.ControlType.ProgrammaticName -match 'Button|Edit' -and -not $_.Current.Name.Trim() }) | ForEach-Object { $_.Current.AutomationId }) -join ',')
} finally { Stop-Process -Id $p.Id -ErrorAction SilentlyContinue }
"slow found: $($totals.tp)  missed: $($totals.fn)  false alarms: $($totals.fp)  correctly not flagged: $($totals.tn)"
