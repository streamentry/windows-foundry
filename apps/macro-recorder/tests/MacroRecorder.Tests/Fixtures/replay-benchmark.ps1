param([Parameter(Mandatory)][string]$App, [Parameter(Mandatory)][string]$Impostor, [string]$Fx = $PSScriptRoot)
# Records the Approve click once on variant 1, then checks and presses it on variants 1-20 and scores each with score.ps1.
# -Impostor: a copy of powershell.exe named invoice-impostor.exe. Moves the mouse pointer once, onto the Approve button.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Name Dpi -Namespace W -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y); [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int cx,int cy,uint f);'
[void][W.Dpi]::SetProcessDPIAware()
$A = [Windows.Automation.AutomationElement]; $S = [Windows.Automation.TreeScope]
function Find-Top($pred) { for ($i = 0; $i -lt 60; $i++) { $w = $A::RootElement.FindAll($S::Children, [Windows.Automation.Condition]::TrueCondition) | Where-Object $pred | Select-Object -First 1; if ($w) { return $w }; Start-Sleep -Milliseconds 250 } }
function By-Id($root, $id) { $root.FindFirst($S::Descendants, [Windows.Automation.PropertyCondition]::new($A::AutomationIdProperty, $id)) }
function Press($el) { $el.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
$env:DOTNET_ROOT = 'C:\Users\vieth\.dotnet'
$log = Join-Path $env:TEMP 'wf-invoice-clicks.log'
$proc = Start-Process $App -PassThru
$me = Find-Top { $_.Current.ProcessId -eq [int]$proc.Id }
[void][W.Dpi]::SetWindowPos([IntPtr]$me.Current.NativeWindowHandle, [IntPtr]::Zero, 1000, 40, 900, 900, 0x14)
Start-Sleep 1
# Record once, on the baseline window.
Remove-Item $log -ErrorAction SilentlyContinue
$ids = & "$Fx\start-variant.ps1" -Variant 1 -Log $log
$inv = Find-Top { $_.Current.Name -eq 'Invoice 1001' }
$r = (By-Id $inv 'ApproveButton').Current.BoundingRectangle
Press (By-Id $me 'RecordClick')
[void][W.Dpi]::SetCursorPos([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2))
Start-Sleep 5
"recorded: " + (By-Id $me 'ClickStep').Current.Name
$ids | ForEach-Object { Stop-Process -Id $_ -ErrorAction SilentlyContinue }
Start-Sleep 1
$results = foreach ($v in 1..20) {
  Remove-Item $log -ErrorAction SilentlyContinue
  $ids = & "$Fx\start-variant.ps1" -Variant $v -Log $log -Impostor $Impostor
  $t0 = Get-Date
  Press (By-Id $me 'CheckClick'); Start-Sleep -Milliseconds 1500
  $status = (By-Id $me 'Status').Current.Name
  $run = By-Id $me 'RunClick'
  if ($run.Current.IsEnabled) { Press $run; Start-Sleep -Milliseconds 1500; $status = (By-Id $me 'Status').Current.Name }
  Start-Sleep -Milliseconds 500
  $row = & "$Fx\score.ps1" -Variant $v -Log $log
  $row | Add-Member Status $status -PassThru
  $ids | ForEach-Object { Stop-Process -Id $_ -ErrorAction SilentlyContinue }
  Get-Process powershell, invoice-impostor -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like 'Invoice*' -or $_.MainWindowTitle -eq 'Unrelated window' } | Stop-Process -ErrorAction SilentlyContinue
  Start-Sleep 1
}
Stop-Process -Id $proc.Id
$results | Format-Table Variant, Expected, Outcome, WrongPresses, Status -Wrap -AutoSize | Out-String -Width 250
