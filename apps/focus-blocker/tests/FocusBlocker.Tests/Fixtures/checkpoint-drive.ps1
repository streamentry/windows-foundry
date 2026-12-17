param([string]$Exe)
# Drives Intentional Focus through its real window: start a session where Character Map (charmap) asks to check in,
# work in a synthetic task window, switch to Character Map, and check the checkpoint, "Back to it", "Stay 5 minutes",
# a switch to an unlisted app, and the counts. Clicks are real mouse input on the app's own buttons.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Namespace W -Name U -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
[DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool r);
[DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e);
'@
[W.U]::SetProcessDPIAware() | Out-Null
$U = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.TreeScope]
function Find($id) { $win.FindFirst($T::Descendants, [Windows.Automation.PropertyCondition]::new($U::AutomationIdProperty, $id)) }
function ById($id) { for ($i = 0; $i -lt 50; $i++) { $e = Find $id; if ($e) { return $e }; Start-Sleep -Milliseconds 100 }; throw "no $id" }
function Set-Val($id, $v) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($v) }
function Click($id) { $r = (ById $id).Current.BoundingRectangle; [W.U]::SetCursorPos([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) | Out-Null; Start-Sleep -Milliseconds 100; [W.U]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [W.U]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 400 }
function Front($h) { [W.U]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [W.U]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero); [W.U]::SetForegroundWindow($h) | Out-Null; Start-Sleep -Milliseconds 300 }
function Topmost { ([W.U]::GetWindowLong($appHwnd, -20) -band 8) -ne 0 }
# Waits up to 2 s for the checkpoint; returns milliseconds, or -1 if it never appeared.
function Await-Checkpoint { $sw = [Diagnostics.Stopwatch]::StartNew(); while ($sw.ElapsedMilliseconds -lt 2000) { if ((Find 'BackToTask') -and (Topmost)) { return $sw.ElapsedMilliseconds }; Start-Sleep -Milliseconds 25 }; -1 }
function Check($name, $ok) { "{0,-58} {1}" -f $name, ($(if ($ok) { 'PASS' } else { 'FAIL' })); if (-not $ok) { $script:failed++ } }
$failed = 0

$app = Start-Process $Exe -PassThru
$task = Start-Process powershell -ArgumentList '-NoProfile -Command "Add-Type -AssemblyName System.Windows.Forms; $f=[Windows.Forms.Form]::new(); $f.Text=''WF Task''; $f.Width=600; $f.Height=300; [Windows.Forms.Application]::Run($f)"' -PassThru
$map = $null
try {
  $win = $null; for ($i = 0; $i -lt 60 -and -not $win; $i++) { Start-Sleep -Milliseconds 300; $win = $U::RootElement.FindFirst($T::Children, [Windows.Automation.PropertyCondition]::new($U::ProcessIdProperty, $app.Id)) }
  $appHwnd = [IntPtr]$win.Current.NativeWindowHandle
  # Keep the app on the left of the screen so real clicks land on it, not on windows the test does not own.
  [W.U]::MoveWindow($appHwnd, 0, 0, 900, 1000, $true) | Out-Null; Start-Sleep -Milliseconds 300
  Set-Val 'Intention' 'Write the release notes'; Set-Val 'Minutes' '10'; Set-Val 'CheckApps' 'charmap.exe'
  Click 'Start'
  "status: " + (ById 'Status').Current.Name
  for ($i = 0; $i -lt 30 -and $task.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 200; $task.Refresh() }
  $taskHwnd = $task.MainWindowHandle
  Front $taskHwnd
  Check 'Working in the task window: no checkpoint' (-not (Find 'BackToTask'))

  $map = Start-Process charmap.exe -PassThru
  # Time from Character Map's window appearing, not from its process start.
  for ($i = 0; $i -lt 50 -and $map.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 50; $map.Refresh() }
  $ms = Await-Checkpoint
  Check "Switch to Character Map: checkpoint shown ($ms ms)" ($ms -ge 0)
  Check 'Checkpoint shows the planned next action' ((ById 'CheckpointIntention').Current.Name -eq 'Write the release notes')
  Click 'BackToTask'
  Check 'Back to it: task window is in front again' ([W.U]::GetForegroundWindow() -eq $taskHwnd)
  Check 'Back to it: checkpoint closed and window no longer on top' (-not (Find 'BackToTask') -and -not (Topmost))

  for ($i = 0; $i -lt 30 -and $map.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 200; $map.Refresh() }
  Front $map.MainWindowHandle
  $ms = Await-Checkpoint
  Check "Second switch to Character Map: checkpoint shown ($ms ms)" ($ms -ge 0)
  Click 'StayHere'
  Check 'Stay 5 minutes: checkpoint closed' (-not (Find 'BackToTask'))
  Front $taskHwnd; Front $map.MainWindowHandle
  Check 'Within the 5 minutes: switching again asks nothing' ((Await-Checkpoint) -lt 0)

  Front $taskHwnd
  Check 'Switch to an unlisted app (task): no checkpoint' (-not (Find 'BackToTask'))
  Click 'End'
  $status = (ById 'Status').Current.Name
  "status: $status"
  Check 'Counts: 2 checkpoints, 1 went back, 1 stayed' ($status -like '*Checkpoints this session: 2. Went back: 1. Stayed: 1.*')
  $all = $win.FindAll($T::Descendants, [Windows.Automation.Condition]::TrueCondition)
  "unnamed buttons/edits/combos: " + ((@($all | Where-Object { $_.Current.ControlType.ProgrammaticName -match 'Button|Edit|ComboBox' -and -not $_.Current.Name.Trim() }) | ForEach-Object { $_.Current.AutomationId }) -join ',')
} finally {
  foreach ($p in $app, $task, $map) { if ($p) { Stop-Process -Id $p.Id -ErrorAction SilentlyContinue } }
}
"failed checks: $failed"
