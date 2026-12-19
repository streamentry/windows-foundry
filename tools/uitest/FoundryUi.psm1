# Shared UI Automation helpers for driving Windows Foundry apps from PowerShell.
# Replaces the ById/Set-Val/Get-Val/Invoke-Button helpers each drive script used to copy.
# Import with: Import-Module (Join-Path $repo 'tools/uitest/FoundryUi.psm1') -Force
Set-StrictMode -Version Latest
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing

$script:U = [Windows.Automation.AutomationElement]
$script:Scope = [Windows.Automation.TreeScope]

Add-Type -Namespace FoundryUi -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
[DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
[DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT value, int size);
public struct RECT { public int Left, Top, Right, Bottom; }
'@
# Per-monitor DPI awareness so window rectangles are in physical pixels.
[void][FoundryUi.Native]::SetProcessDpiAwarenessContext([IntPtr]::new(-4))

function Start-FoundryApp {
  <# Starts an app and waits for its top-level UI Automation window. Returns @{ Process; Window; StartupMs }. #>
  param([Parameter(Mandatory)][string]$Exe, [string[]]$Arguments = @(), [hashtable]$Environment = @{}, [int]$TimeoutSeconds = 30)
  if (-not (Test-Path $Exe)) { throw "App executable not found: $Exe" }
  $saved = @{}
  foreach ($k in $Environment.Keys) { $saved[$k] = [Environment]::GetEnvironmentVariable($k); [Environment]::SetEnvironmentVariable($k, $Environment[$k]) }
  try {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $start = @{ FilePath = $Exe; PassThru = $true }
    if ($Arguments.Count) { $start.ArgumentList = $Arguments }
    $process = Start-Process @start
  } finally {
    foreach ($k in $saved.Keys) { [Environment]::SetEnvironmentVariable($k, $saved[$k]) }
  }
  $condition = [Windows.Automation.PropertyCondition]::new($script:U::ProcessIdProperty, $process.Id)
  $window = $null
  while (-not $window -and $clock.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
    if ($process.HasExited) { throw "App exited during startup with code $($process.ExitCode): $Exe" }
    Start-Sleep -Milliseconds 100
    $window = $script:U::RootElement.FindFirst($script:Scope::Children, $condition)
  }
  if (-not $window) { Stop-Process -Id $process.Id -ErrorAction SilentlyContinue; throw "No window within $TimeoutSeconds s: $Exe" }
  [pscustomobject]@{ Process = $process; Window = $window; StartupMs = [int]$clock.Elapsed.TotalMilliseconds }
}

function Stop-FoundryApp {
  param([Parameter(Mandatory)]$App)
  if (-not $App.Process.HasExited) { Stop-Process -Id $App.Process.Id -ErrorAction SilentlyContinue; $App.Process.WaitForExit(5000) | Out-Null }
}

function Find-FoundryElement {
  <# Waits for a descendant by AutomationId (default) or Name. Throws with the id when it never appears. #>
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Id, [switch]$ByName, [int]$TimeoutMs = 10000)
  $property = if ($ByName) { $script:U::NameProperty } else { $script:U::AutomationIdProperty }
  $condition = [Windows.Automation.PropertyCondition]::new($property, $Id)
  $clock = [Diagnostics.Stopwatch]::StartNew()
  do {
    $e = $App.Window.FindFirst($script:Scope::Descendants, $condition)
    if ($e) { return $e }
    Start-Sleep -Milliseconds 100
  } while ($clock.ElapsedMilliseconds -lt $TimeoutMs)
  throw "Element not found: $Id"
}

function Set-FoundryValue {
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Id, [Parameter(Mandatory)][AllowEmptyString()][string]$Value)
  (Find-FoundryElement $App $Id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Value)
}

function Get-FoundryValue {
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Id)
  $e = Find-FoundryElement $App $Id
  $pattern = $null
  if ($e.TryGetCurrentPattern([Windows.Automation.ValuePattern]::Pattern, [ref]$pattern)) { return $pattern.Current.Value }
  $e.Current.Name
}

function Invoke-FoundryButton {
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Id)
  (Find-FoundryElement $App $Id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Wait-FoundryText {
  <# Waits until an element's value or name matches a regex (or stops matching, with -Not). Returns the final text. #>
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Id, [Parameter(Mandatory)][string]$Pattern, [switch]$Not, [int]$TimeoutMs = 30000)
  $clock = [Diagnostics.Stopwatch]::StartNew()
  do {
    $text = Get-FoundryValue $App $Id
    if (($text -match $Pattern) -ne [bool]$Not) { return $text }
    Start-Sleep -Milliseconds 50
  } while ($clock.ElapsedMilliseconds -lt $TimeoutMs)
  throw "Timed out waiting for $Id to $(if ($Not) { 'stop matching' } else { 'match' }) '$Pattern'; last text: $text"
}

function Get-FoundryAccessibilityIssues {
  <# Lists interactive controls a screen reader cannot name, and controls with no AutomationId to drive. #>
  param([Parameter(Mandatory)]$App)
  $interactive = 'Button|Edit|CheckBox|RadioButton|ComboBox|ListItem|MenuItem|Hyperlink|Slider|TabItem|ToggleButton'
  $all = $App.Window.FindAll($script:Scope::Descendants, [Windows.Automation.Condition]::TrueCondition)
  foreach ($e in $all) {
    $c = $e.Current
    $type = $c.ControlType.ProgrammaticName -replace '^ControlType\.', ''
    if ($type -notmatch "^($interactive)$" -or $c.IsOffscreen) { continue }
    if (-not $c.Name.Trim()) { [pscustomobject]@{ Issue = 'NoAccessibleName'; Type = $type; AutomationId = $c.AutomationId } }
  }
}

function Save-FoundryWindowImage {
  <# Captures the app window as PNG. Uses PrintWindow with full content so covering windows are not included. #>
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Path)
  $hwnd = [IntPtr]$App.Window.Current.NativeWindowHandle
  [void][FoundryUi.Native]::SetForegroundWindow($hwnd)
  Start-Sleep -Milliseconds 400
  $r = [FoundryUi.Native+RECT]::new()
  if (-not [FoundryUi.Native]::GetWindowRect($hwnd, [ref]$r)) { throw 'GetWindowRect failed' }
  $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
  if ($w -le 0 -or $h -le 0) { throw "Window has no size: ${w}x$h" }
  # GetWindowRect includes the invisible resize border; DWM's extended frame bounds are the visible window.
  $v = [FoundryUi.Native+RECT]::new()
  if ([FoundryUi.Native]::DwmGetWindowAttribute($hwnd, 9, [ref]$v, 16) -ne 0) { $v = $r }
  $crop = [Drawing.Rectangle]::new($v.Left - $r.Left, $v.Top - $r.Top, $v.Right - $v.Left, $v.Bottom - $v.Top)
  $full = [Drawing.Bitmap]::new($w, $h)
  $g = [Drawing.Graphics]::FromImage($full)
  try {
    $hdc = $g.GetHdc()
    $ok = [FoundryUi.Native]::PrintWindow($hwnd, $hdc, 2)
    $g.ReleaseHdc($hdc)
    if (-not $ok) { $g.CopyFromScreen($r.Left, $r.Top, 0, 0, $full.Size) }
    $bitmap = $full.Clone($crop, $full.PixelFormat)
    New-Item -ItemType Directory -Force -Path (Split-Path $Path) | Out-Null
    $bitmap.Save($Path, [Drawing.Imaging.ImageFormat]::Png)
    $w = $crop.Width; $h = $crop.Height
    $bitmap.Dispose()
  } finally { $g.Dispose(); $full.Dispose() }
  [pscustomobject]@{ Path = $Path; Width = $w; Height = $h; Dpi = [FoundryUi.Native]::GetDpiForWindow($hwnd) }
}

function Set-FoundryAppTheme {
  <# Sets the per-user app theme that WinUI apps follow. Returns the previous value so callers can restore it. #>
  param([Parameter(Mandatory)][ValidateSet('Light', 'Dark')][string]$Theme)
  $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
  if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
  $previous = (Get-ItemProperty -Path $key -Name AppsUseLightTheme -ErrorAction SilentlyContinue).AppsUseLightTheme
  Set-ItemProperty -Path $key -Name AppsUseLightTheme -Value ([int]($Theme -eq 'Light')) -Type DWord
  $previous
}

function Restore-FoundryAppTheme {
  param($Previous)
  $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
  if ($null -eq $Previous) { Remove-ItemProperty -Path $key -Name AppsUseLightTheme -ErrorAction SilentlyContinue }
  else { Set-ItemProperty -Path $key -Name AppsUseLightTheme -Value $Previous -Type DWord }
}

Export-ModuleMember -Function Start-FoundryApp, Stop-FoundryApp, Find-FoundryElement, Set-FoundryValue, Get-FoundryValue,
  Invoke-FoundryButton, Wait-FoundryText, Get-FoundryAccessibilityIssues, Save-FoundryWindowImage, Set-FoundryAppTheme, Restore-FoundryAppTheme
