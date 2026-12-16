param([ValidateSet('Make', 'OpenAll', 'Measure', 'CloseAll', 'Rename', 'Unrename')][string]$Action = 'Measure', [string]$Root = 'C:\wfrec\proj', [int]$WaitSeconds = 0)
# Synthetic project for Project Recovery comparisons: 8 folders (File Explorer) and 4 text files (Notepad) = 12 resources.
# Measure lists File Explorer windows/tabs and Notepad windows/tabs through UI Automation and reports, per resource,
# how many times it is on screen. Ready = at least once; duplicates = extra copies. CloseAll closes only File Explorer
# windows showing fixture folders and Notepad windows (run it only when no other Notepad window matters).
$folders = 'specs', 'drafts', 'invoices', 'assets', 'research', 'archive', 'meetings', 'exports'
$files = 'plan.txt', 'todo.txt', 'notes.txt', 'contacts.txt'
$resources = @($folders | ForEach-Object { [pscustomobject]@{ Name = $_; Kind = 'Folder'; Path = Join-Path $Root $_ } }) + @($files | ForEach-Object { [pscustomobject]@{ Name = $_; Kind = 'File'; Path = Join-Path $Root $_ } })
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]; $S = [Windows.Automation.TreeScope]
function Get-Views {
  $views = @()
  foreach ($w in $A::RootElement.FindAll($S::Children, [Windows.Automation.Condition]::TrueCondition)) {
    $cls = $w.Current.ClassName
    if ($cls -notin 'CabinetWClass', 'Notepad') { continue }
    $tabs = $w.FindAll($S::Descendants, [Windows.Automation.PropertyCondition]::new($A::ControlTypeProperty, [Windows.Automation.ControlType]::TabItem))
    if ($tabs.Count -gt 0) { foreach ($t in $tabs) { $views += [pscustomobject]@{ Class = $cls; Name = $t.Current.Name; Hwnd = $w.Current.NativeWindowHandle } } }
    else { $views += [pscustomobject]@{ Class = $cls; Name = $w.Current.Name; Hwnd = $w.Current.NativeWindowHandle } } }
  $views }
function Test-Shows($r, $v) {
  $n = $v.Name.Trim().TrimStart('*', [char]0x2022, ' ')
  if ($r.Kind -eq 'Folder') { $v.Class -eq 'CabinetWClass' -and ($n -eq $r.Name -or $n -like "$($r.Name) - *" -or $n -eq $r.Path) }
  else { $v.Class -eq 'Notepad' -and ($n -eq $r.Name -or $n -like "$($r.Name) - *" -or $n -like "$($r.Name). *") } }
function Measure-Now {
  $views = Get-Views
  foreach ($r in $resources) { $c = @($views | Where-Object { Test-Shows $r $_ }).Count; [pscustomobject]@{ Name = $r.Name; Kind = $r.Kind; Shown = $c } } }
switch ($Action) {
  'Make' { foreach ($r in $resources) { if ($r.Kind -eq 'Folder') { New-Item -ItemType Directory -Force $r.Path | Out-Null; Set-Content (Join-Path $r.Path 'readme.txt') "Synthetic $($r.Name) folder" } else { Set-Content $r.Path "Synthetic $($r.Name)" } } }
  'OpenAll' { foreach ($r in $resources) { if ($r.Kind -eq 'Folder') { Start-Process explorer.exe $r.Path } else { Start-Process notepad.exe $r.Path }; Start-Sleep -Milliseconds 700 } }
  'Rename' { Rename-Item (Join-Path $Root 'archive') 'archive-2026' }
  'Unrename' { if (Test-Path (Join-Path $Root 'archive-2026')) { Rename-Item (Join-Path $Root 'archive-2026') 'archive' } }
  'CloseAll' {
    Add-Type -Name M -Namespace WfRec -MemberDefinition '[DllImport("user32.dll")] public static extern IntPtr PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);'
    $names = $resources.Name + 'archive-2026' + 'Home' + 'Documents'
    foreach ($w in $A::RootElement.FindAll($S::Children, [Windows.Automation.Condition]::TrueCondition)) {
      $cls = $w.Current.ClassName
      $mine = ($cls -eq 'Notepad') -or ($cls -eq 'CabinetWClass' -and @($names | Where-Object { $w.Current.Name -eq $_ -or $w.Current.Name -like "$_ - *" }).Count -gt 0)
      if ($mine) { [void][WfRec.M]::PostMessage([IntPtr]$w.Current.NativeWindowHandle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) } }
    Start-Sleep 2 }
  'Measure' {
    $t0 = Get-Date; $rows = Measure-Now
    while ($WaitSeconds -gt 0 -and ((Get-Date) - $t0).TotalSeconds -lt $WaitSeconds -and @($rows | Where-Object Shown -eq 0).Count -gt 0) { Start-Sleep -Milliseconds 500; $rows = Measure-Now }
    $rows
    $ready = @($rows | Where-Object Shown -ge 1).Count; $dup = ($rows | ForEach-Object { [Math]::Max(0, $_.Shown - 1) } | Measure-Object -Sum).Sum
    "READY $ready/12  DUPLICATES $dup  AFTER $([Math]::Round(((Get-Date) - $t0).TotalSeconds, 1)) s" } }

