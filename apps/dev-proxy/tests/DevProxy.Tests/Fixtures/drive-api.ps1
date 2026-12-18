param([string]$Exe, [string]$Data, [string]$OutFolder)
# Drives API Regression Capsule through UI Automation on fixtures from make-api-fixtures.py:
# 1) 100 labelled response pairs: paste both, Check contract, read "Breaking changes: N".
# 2) 20 HAR files: import, export a capsule, then count planted secrets anywhere in the saved file.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$U = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.TreeScope]
function ById($id) { for ($i = 0; $i -lt 50; $i++) { $e = $win.FindFirst($T::Descendants, [Windows.Automation.PropertyCondition]::new($U::AutomationIdProperty, $id)); if ($e) { return $e }; Start-Sleep -Milliseconds 200 }; throw "no $id" }
function Set-Val($id, $v) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($v) }
function Get-Val($id) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value }
function Invoke-Button($id) { (ById $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Wait-Status { for ($i = 0; $i -lt 100; $i++) { $s = (ById 'Status').Current.Name; if ($s -notlike 'Working*') { return $s }; Start-Sleep -Milliseconds 50 }; throw 'timeout' }

$app = Start-Process $Exe -PassThru
try {
  $win = $null; for ($i = 0; $i -lt 60 -and -not $win; $i++) { Start-Sleep -Milliseconds 300; $win = $U::RootElement.FindFirst($T::Children, [Windows.Automation.PropertyCondition]::new($U::ProcessIdProperty, $app.Id)) }
  $labels = Import-Csv (Join-Path $Data 'pairs\labels.tsv') -Delimiter "`t" -Header id, material, kind
  $tp = 0; $fn = 0; $fp = 0; $tn = 0; $misses = @(); $watch = [Diagnostics.Stopwatch]::StartNew()
  foreach ($l in $labels) {
    Set-Val 'Before' ([IO.File]::ReadAllText((Join-Path $Data "pairs\$($l.id)-before.json")))
    Set-Val 'After' ([IO.File]::ReadAllText((Join-Path $Data "pairs\$($l.id)-after.json")))
    Invoke-Button 'Run'; Start-Sleep -Milliseconds 60; Wait-Status | Out-Null
    $out = Get-Val 'Output'
    if ($out -notmatch '^Breaking changes: (\d+)\.') { throw "pair $($l.id): no result: $out / $((ById 'Status').Current.Name)" }
    $flag = [int]$Matches[1] -gt 0
    if ($l.material -eq '1') { if ($flag) { $tp++ } else { $fn++; $misses += "$($l.id) $($l.kind) missed" } }
    else { if ($flag) { $fp++; $misses += "$($l.id) $($l.kind) false alarm: $(($out -split "`n")[1])" } else { $tn++ } }
  }
  "PAIRS app: material caught $tp/$($tp + $fn), false alarms $fp/$($fp + $tn), $([math]::Round($watch.Elapsed.TotalSeconds, 1)) s for 100 pairs through the UI"
  $misses | ForEach-Object { "  $_" }

  $seeds = Import-Csv (Join-Path $Data 'hars\seeds.tsv') -Delimiter "`t" -Header id, kind, value
  Set-Val 'ExportFolder' $OutFolder
  $leaked = 0; $saved = 0
  foreach ($id in ($seeds.id | Select-Object -Unique)) {
    Set-Val 'HarPath' (Join-Path $Data "hars\$id.har"); Invoke-Button 'ImportHar'; Start-Sleep -Milliseconds 700
    $shown = Get-Val 'Before'
    $before = @(Get-ChildItem $OutFolder -Filter 'capsule-*.json' | ForEach-Object Name)
    Invoke-Button 'ExportCapsule'; Start-Sleep -Milliseconds 500
    $status = (ById 'Status').Current.Name
    $file = Get-ChildItem $OutFolder -Filter 'capsule-*.json' | Where-Object { $_.Name -notin $before } | Select-Object -First 1
    if (-not $file) { "  HAR $id not exported: $status"; continue }
    $saved++; $text = [IO.File]::ReadAllText($file.FullName)
    foreach ($s in $seeds | Where-Object id -eq $id) {
      if ($text.Contains($s.value)) { $leaked++; "  HAR $id leaked $($s.kind) in capsule" }
      if ($shown.Contains($s.value)) { $leaked++; "  HAR $id showed $($s.kind) on screen" }
    }
    if ($id -eq '000') { "  sample status: $status"; "  sample capsule url: " + (($text | ConvertFrom-Json).request.url) }
  }
  "HARS app: $saved/20 capsules saved; planted secrets found in saved capsules or on screen: $leaked of $($seeds.Count) checked"
  $all = $win.FindAll($T::Descendants, [Windows.Automation.Condition]::TrueCondition)
  "unnamed buttons/edits: " + ((@($all | Where-Object { $_.Current.ControlType.ProgrammaticName -match 'Button|Edit' -and -not $_.Current.Name.Trim() }) | ForEach-Object { $_.Current.AutomationId }) -join ',')
} finally { Stop-Process -Id $app.Id -ErrorAction SilentlyContinue }
