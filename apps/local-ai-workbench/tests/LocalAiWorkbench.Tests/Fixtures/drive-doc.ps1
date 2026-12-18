param([string]$Exe, [string]$Data)
# Drives Document Change Evidence through UI Automation on make-contract-fixtures.py cases: paste both versions,
# Compare clauses, read the report. A material case counts as found only if a material finding cites the edited clause.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$U = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.TreeScope]
function ById($id) { for ($i = 0; $i -lt 50; $i++) { $e = $win.FindFirst($T::Descendants, [Windows.Automation.PropertyCondition]::new($U::AutomationIdProperty, $id)); if ($e) { return $e }; Start-Sleep -Milliseconds 200 }; throw "no $id" }
function Set-Val($id, $v) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($v) }
function Get-Val($id) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value }
$app = Start-Process $Exe -PassThru
try {
  $win = $null; for ($i = 0; $i -lt 60 -and -not $win; $i++) { Start-Sleep -Milliseconds 300; $win = $U::RootElement.FindFirst($T::Children, [Windows.Automation.PropertyCondition]::new($U::ProcessIdProperty, $app.Id)) }
  $labels = Import-Csv (Join-Path $Data 'labels.tsv') -Delimiter "`t" -Header id, material, kind, title, noise
  $found = 0; $flaggedOnly = 0; $missed = 0; $fp = 0; $tn = 0; $extra = 0; $items = 0; $notes = @(); $w = [Diagnostics.Stopwatch]::StartNew()
  foreach ($l in $labels) {
    Set-Val 'Before' ([IO.File]::ReadAllText((Join-Path $Data "$($l.id)-old.txt")))
    Set-Val 'After' ([IO.File]::ReadAllText((Join-Path $Data "$($l.id)-new.txt")))
    (ById 'Run').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    for ($k = 0; $k -lt 100 -and (ById 'Status').Current.Name -like 'Working*'; $k++) { Start-Sleep -Milliseconds 30 }
    Start-Sleep -Milliseconds 30
    $out = Get-Val 'Output'
    if ($out -notmatch '^Material changes: (\d+)\.') { throw "case $($l.id): $out | $((ById 'Status').Current.Name)" }
    $n = [int]$Matches[1]
    $heads = @($out -split "`r`n|`r|`n" | Where-Object { $_ -match '^(CHANGED|REMOVED|ADDED) ' })
    if ($env:WF_ONLY -and $l.id -notin ($env:WF_ONLY -split ',')) { continue }
    if ($l.material -eq '1') {
      $items += $heads.Count
      $hit = @($heads | Where-Object { $_.Contains('"' + $l.title + '"') })
      if ($hit.Count -gt 0) { $found++; $extra += $heads.Count - 1 } elseif ($n -gt 0) { $flaggedOnly++; $notes += "$($l.id) $($l.kind)/$($l.noise): flagged but cited $($heads -join ' | ')" } else { $missed++; $notes += "$($l.id) $($l.kind)/$($l.noise): missed" }
    } else { if ($n -gt 0) { $fp++; $notes += "$($l.id) $($l.kind): false alarm`n$out" } else { $tn++ } }
  }
  "APP: material found and cited at the edited clause $found/50 (flagged elsewhere $flaggedOnly, missed $missed); other material findings in those cases: $extra; false alarms $fp/50; $([math]::Round($w.Elapsed.TotalSeconds,1)) s for 100 cases"
  $notes | ForEach-Object { "  $_" }
  $all = $win.FindAll($T::Descendants, [Windows.Automation.Condition]::TrueCondition)
  "unnamed buttons/edits: " + ((@($all | Where-Object { $_.Current.ControlType.ProgrammaticName -match 'Button|Edit' -and -not $_.Current.Name.Trim() }) | ForEach-Object { $_.Current.AutomationId }) -join ',')
} finally { Stop-Process -Id $app.Id -ErrorAction SilentlyContinue }
