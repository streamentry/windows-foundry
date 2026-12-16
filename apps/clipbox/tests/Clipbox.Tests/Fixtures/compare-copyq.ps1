param([string]$Fx = (Join-Path $PSScriptRoot 'clipboard-workload.ps1'),
      [Parameter(Mandatory)][string]$App, [Parameter(Mandatory)][string]$WorkDir)
# Needs: a copy of powershell.exe named snippet-editor.exe in -WorkDir (the stand-in allowed editor), CopyQ installed.
# CopyQ runs in its own session (wfbench2), which is deleted at the end.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$here = $WorkDir; $plan = Join-Path $here 'plan.tsv'; $q = "$env:LOCALAPPDATA\Programs\CopyQ\copyq.exe"
& powershell -NoProfile -ExecutionPolicy Bypass -File $Fx -Plan $plan
$A = [Windows.Automation.AutomationElement]; $P = [Windows.Automation.AutomationElement]::AutomationIdProperty
function Find($root, $id) { for ($i = 0; $i -lt 40; $i++) { $e = $root.FindFirst([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.PropertyCondition]::new($P, $id)); if ($e) { return $e }; Start-Sleep -Milliseconds 250 }; throw "no $id" }
$proc = Start-Process $App -PassThru; Start-Sleep 4
$win = $null; for ($i = 0; $i -lt 40 -and -not $win; $i++) { $win = $A::RootElement.FindFirst([Windows.Automation.TreeScope]::Children, [Windows.Automation.PropertyCondition]::new($A::ProcessIdProperty, [int]$proc.Id)); Start-Sleep -Milliseconds 250 }
(Find $win 'AllowedApps').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('snippet-editor')
(Find $win 'CaptureOn').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
Start-Sleep 1; "ClipBox: " + (Find $win 'CaptureStatus').Current.Name
$cq = Start-Process $q -ArgumentList '--session=wfbench2' -PassThru; Start-Sleep 5
$start = [DateTime]::UtcNow.AddSeconds(3).Ticks
$e = Start-Process (Join-Path $here 'snippet-editor.exe') -ArgumentList '-NoProfile', '-Sta', '-ExecutionPolicy', 'Bypass', '-File', $Fx, '-Plan', $plan, '-Role', 'editor', '-StartTicks', $start -PassThru -WindowStyle Hidden
$t = Start-Process powershell -ArgumentList '-NoProfile', '-Sta', '-ExecutionPolicy', 'Bypass', '-File', $Fx, '-Plan', $plan, '-Role', 'terminal', '-StartTicks', $start -PassThru -WindowStyle Hidden
$e.WaitForExit(); $t.WaitForExit(); Start-Sleep 3
"ClipBox: " + (Find $win 'CaptureStatus').Current.Name
$qbox = (Find $win 'Query').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern); $rows = Find $win 'Rows'
$names = foreach ($m in (Import-Csv $plan -Delimiter "`t").marker) {
  $qbox.SetValue($m); Start-Sleep -Milliseconds 150
  $hit = @($rows.FindAll([Windows.Automation.TreeScope]::Children, [Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like "*$m*" }).Count
  if ($hit) { $m } }
$cbText = $names -join "`n"
Start-Process $q -ArgumentList '--session=wfbench2', 'eval', 'for(i=0;i<count();++i){print(str(read(i)));print(String.fromCharCode(10))}' -RedirectStandardOutput (Join-Path $here 'cq.txt') -Wait -NoNewWindow
$cqText = Get-Content (Join-Path $here 'cq.txt') -Raw
"ClipBox markers found by search: $(@($names).Count)"
Import-Csv $plan -Delimiter "`t" | Group-Object kind | Sort-Object Name | ForEach-Object {
  $cb = @($_.Group | Where-Object { $cbText.Contains($_.marker) }).Count; $c = @($_.Group | Where-Object { $cqText.Contains($_.marker) }).Count
  '{0,-26} n={1,3}  ClipBox kept={2,3}  CopyQ kept={3,3}' -f $_.Name, $_.Count, $cb, $c }
Start-Process $q -ArgumentList '--session=wfbench2', 'exit' -Wait -NoNewWindow
Stop-Process -Id $proc.Id
Remove-Item "$env:LOCALAPPDATA\copyq-wfbench2", "$env:APPDATA\copyq-wfbench2", (Join-Path $here 'cq.txt') -Recurse -Force -ErrorAction SilentlyContinue
