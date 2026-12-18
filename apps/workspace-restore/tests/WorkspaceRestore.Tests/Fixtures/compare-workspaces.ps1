param([Parameter(Mandatory)][ValidateSet('Workspaces', 'App')][string]$Tool, [Parameter(Mandatory)][ValidateSet('Clean', 'Changed')][string]$Scenario,
      [string]$WorkspaceId, [string]$App, [string]$Root = 'C:\wfrec\proj', [int]$Seconds = 30)
# One recovery run on the 12-resource fixture (project-fixture.ps1). Clean: everything closed. Changed: 'archive' renamed to
# 'archive-2026' and the 'specs' and 'exports' folders already open. Polls the screen for $Seconds and reports ready
# resources, duplicates, stray File Explorer windows (not showing a fixture folder) and when the last resource appeared.
$fx = Join-Path $PSScriptRoot 'project-fixture.ps1'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]; $S = [Windows.Automation.TreeScope]
& $fx -Action CloseAll -Root $Root | Out-Null
Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process
& $fx -Action Unrename -Root $Root
if ($Scenario -eq 'Changed') {
  & $fx -Action Rename -Root $Root
  Start-Process explorer.exe (Join-Path $Root 'specs'); Start-Sleep 1; Start-Process explorer.exe (Join-Path $Root 'exports'); Start-Sleep 3 }
$before = @(& $fx -Action Measure -Root $Root | Where-Object { $_.PSObject.Properties['Shown'] })
$t0 = Get-Date
if ($Tool -eq 'Workspaces') { Start-Process "$env:LOCALAPPDATA\PowerToys\PowerToys.WorkspacesLauncher.exe" -ArgumentList $WorkspaceId }
else {
  $me = $A::RootElement.FindFirst($S::Children, [Windows.Automation.PropertyCondition]::new($A::NameProperty, 'Project Recovery'))
  $box = $me.FindFirst($S::Descendants, [Windows.Automation.PropertyCondition]::new($A::NameProperty, 'One local path or HTTP(S) link per line'))
  $list = (('specs', 'drafts', 'invoices', 'assets', 'research', 'archive', 'meetings', 'exports', 'plan.txt', 'todo.txt', 'notes.txt', 'contacts.txt') | ForEach-Object { Join-Path $Root $_ }) -join "`r`n"
  $me.FindFirst($S::Descendants, [Windows.Automation.PropertyCondition]::new($A::NameProperty, 'Project name')).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Fixture project')
  $box.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($list)
  $t0 = Get-Date
  $me.FindFirst($S::Descendants, [Windows.Automation.PropertyCondition]::new($A::NameProperty, 'Resume project')).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
$lastReady = 0; $lastCount = -1; $rows = $null
while (((Get-Date) - $t0).TotalSeconds -lt $Seconds) {
  $rows = @(& $fx -Action Measure -Root $Root | Where-Object { $_.PSObject.Properties['Shown'] })
  $c = @($rows | Where-Object Shown -ge 1).Count
  if ($c -ne $lastCount) { $lastCount = $c; $lastReady = ((Get-Date) - $t0).TotalSeconds }
  Start-Sleep -Milliseconds 500 }
$names = 'specs', 'drafts', 'invoices', 'assets', 'research', 'archive', 'meetings', 'exports'
$stray = @($A::RootElement.FindAll($S::Children, [Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.ClassName -eq 'CabinetWClass' } |
  Where-Object { $t = $_.Current.Name; -not ($names | Where-Object { $t -eq $_ -or $t -like "$_ - *" }) })
$status = ''
if ($Tool -eq 'App') { $status = $A::RootElement.FindFirst($S::Children, [Windows.Automation.PropertyCondition]::new($A::NameProperty, 'Project Recovery')).FindFirst($S::Descendants, [Windows.Automation.PropertyCondition]::new($A::AutomationIdProperty, 'Status')).Current.Name }
$present = if ($Scenario -eq 'Changed') { 11 } else { 12 }
[pscustomobject]@{
  Tool = $Tool; Scenario = $Scenario
  Ready = "$(@($rows | Where-Object Shown -ge 1).Count)/$present"
  Duplicates = ($rows | ForEach-Object { [Math]::Max(0, $_.Shown - 1) } | Measure-Object -Sum).Sum
  StrayExplorerWindows = $stray.Count
  LastChangeSeconds = [Math]::Round($lastReady, 1)
  AlreadyOpenBefore = @($before | Where-Object Shown -ge 1).Count
  AppStatus = $status
  NotReady = (@($rows | Where-Object Shown -eq 0).Name -join ', ') }

