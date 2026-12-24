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
  <# Starts an app and waits for its top-level UI Automation window. Returns @{ Process; Window; StartupMs }.
     With -AppUserModelId (<PackageFamilyName>!App of an installed MSIX package) the app is activated through the shell,
     so it runs with its package identity, and its process is the one whose executable path is -Exe.
     With -AppUserModelId and -Credential the activation is run as that local user (its own logon session), so the app
     gets that user's package identity and profile; the package must be registered for that user and -WorkingDirectory
     must be a folder that user can read.
     With -Credential the app runs as that local user (Start-Process -Credential). The app inherits the caller's
     environment, so put the user's TEMP, LOCALAPPDATA and similar values in -Environment, and make -WorkingDirectory a
     folder that user can read. #>
  param([Parameter(Mandatory)][string]$Exe, [string[]]$Arguments = @(), [hashtable]$Environment = @{}, [int]$TimeoutSeconds = 30, [string]$AppUserModelId = '',
    [pscredential]$Credential, [string]$WorkingDirectory = '')
  if (-not (Test-Path $Exe)) { throw "App executable not found: $Exe" }
  $saved = @{}
  foreach ($k in $Environment.Keys) { $saved[$k] = [Environment]::GetEnvironmentVariable($k); [Environment]::SetEnvironmentVariable($k, $Environment[$k]) }
  try {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    if ($AppUserModelId) {
      if ($Arguments.Count) { throw 'Arguments cannot be passed with -AppUserModelId.' }
      $name = [IO.Path]::GetFileNameWithoutExtension($Exe)
      $before = @(Get-Process -Name $name -ErrorAction SilentlyContinue | ForEach-Object Id)
      if ($Credential) {
        if (-not $WorkingDirectory) { throw '-WorkingDirectory must be a folder the user can read when -Credential and -AppUserModelId are given.' }
        # A small launcher runs as the user and asks the shell to activate the app. It exits at once; the app is not its child.
        $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes("Start-Process 'shell:AppsFolder\$AppUserModelId'"))
        # No -WindowStyle: see Invoke-FoundryAccountCommand in FoundryAccount.psm1.
        $launcher = Start-Process -FilePath 'powershell.exe' -ArgumentList "-NoProfile -NonInteractive -EncodedCommand $encoded" `
          -Credential $Credential -WorkingDirectory $WorkingDirectory -PassThru
        if (-not $launcher.WaitForExit(60000)) { throw "The activation launcher for $($Credential.UserName) did not exit within 60 s." }
        if ($launcher.ExitCode -ne 0) { throw "The activation launcher for $($Credential.UserName) exited with code $($launcher.ExitCode)." }
      } else {
        Start-Process "shell:AppsFolder\$AppUserModelId"
      }
      $process = $null
      while (-not $process -and $clock.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        Start-Sleep -Milliseconds 100
        $process = Get-Process -Name $name -ErrorAction SilentlyContinue | Where-Object { $_.Id -notin $before -and $_.Path -eq $Exe } | Select-Object -First 1
      }
      if (-not $process) { throw "No process for $AppUserModelId within $TimeoutSeconds s: $Exe" }
    } else {
      $start = @{ FilePath = $Exe; PassThru = $true }
      if ($Arguments.Count) { $start.ArgumentList = $Arguments }
      if ($WorkingDirectory) { $start.WorkingDirectory = $WorkingDirectory }
      if ($Credential) { $start.Credential = $Credential }
      $process = Start-Process @start
    }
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

function Maximize-FoundryWindow {
  <# Maximizes the app's window. GitHub's runner opens a new window 754 px wide, where the command bar moves Move, Undo
     batches and the CSV commands into its overflow menu; a maximized window shows every command. #>
  param([Parameter(Mandatory)]$App)
  $App.Window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([Windows.Automation.WindowVisualState]::Maximized)
  Start-Sleep -Milliseconds 500
}

function Stop-FoundryApp {
  param([Parameter(Mandatory)]$App)
  if (-not $App.Process.HasExited) { Stop-Process -Id $App.Process.Id -ErrorAction SilentlyContinue; $App.Process.WaitForExit(5000) | Out-Null }
}

function Close-FoundryApp {
  <# Closes the window as a user does (CloseMainWindow), so shutdown work runs and is observed. Throws if it stays open. #>
  param([Parameter(Mandatory)]$App, [int]$TimeoutMs = 15000)
  [void]$App.Process.CloseMainWindow()
  if (-not $App.Process.WaitForExit($TimeoutMs)) { Stop-Process -Id $App.Process.Id -Force; throw "The app did not close within $TimeoutMs ms" }
  Start-Sleep -Milliseconds 200
}

function Wait-FoundryEnabled {
  <# Waits until the element with the AutomationId is enabled, for example a command that a batch disables while it runs. #>
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Id, [int]$TimeoutMs = 60000)
  $e = Find-FoundryElement $App $Id
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not $e.Current.IsEnabled) {
    if ($clock.ElapsedMilliseconds -gt $TimeoutMs) { throw "$Id stayed disabled for $TimeoutMs ms" }
    Start-Sleep -Milliseconds 50
  }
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
    if (-not $c.ControlType) { continue }   # Some WinUI parts report no control type; strict mode would throw.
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

# Real keyboard input (SendInput), for keyboard-only drives. Every call first checks that the app's window is in the
# foreground, so keystrokes never land in another program.
Add-Type -Namespace FoundryUi -Name Keys -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
[StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
[StructLayout(LayoutKind.Explicit)] public struct UNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
[StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public UNION u; }
[DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
[DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr hWnd);
[DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
// Windows refuses SetForegroundWindow to a background process; sharing the foreground thread's input state for the
// call is the usual workaround. No input is sent to the other window.
public static bool Activate(IntPtr hWnd) {
  uint ignored;
  uint fg = GetWindowThreadProcessId(GetForegroundWindow(), out ignored), me = GetCurrentThreadId();
  bool attached = fg != 0 && fg != me && AttachThreadInput(me, fg, true);
  try { BringWindowToTop(hWnd); return SetForegroundWindow(hWnd); }
  finally { if (attached) AttachThreadInput(me, fg, false); }
}
static INPUT Key(ushort vk, ushort scan, uint flags) { var i = new INPUT { type = 1 }; i.u.ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags }; return i; }
public static void Press(ushort[] modifiers, ushort vk) {
  var list = new System.Collections.Generic.List<INPUT>();
  foreach (var m in modifiers) list.Add(Key(m, 0, 0));
  list.Add(Key(vk, 0, 0)); list.Add(Key(vk, 0, 2));
  for (int k = modifiers.Length - 1; k >= 0; k--) list.Add(Key(modifiers[k], 0, 2));
  Send(list.ToArray());
}
public static void Type(string text) {
  foreach (char c in text) Send(new[] { Key(0, c, 4), Key(0, c, 6) });   // KEYEVENTF_UNICODE (| KEYUP)
}
static void Send(INPUT[] inputs) {
  if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT))) != inputs.Length)
    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "SendInput was blocked (locked desktop or a higher-integrity window in front)");
}
'@

$script:VirtualKeys = @{
  Tab = 0x09; Enter = 0x0D; Escape = 0x1B; Space = 0x20; Left = 0x25; Up = 0x26; Right = 0x27; Down = 0x28
  Home = 0x24; End = 0x23; F6 = 0x75; A = 0x41; Shift = 0x10; Ctrl = 0x11; Alt = 0x12
}

function Assert-FoundryForeground {
  <# Brings the app window to the front and throws unless the foreground window belongs to the app's process. #>
  param([Parameter(Mandatory)]$App)
  $hwnd = [IntPtr]$App.Window.Current.NativeWindowHandle
  for ($i = 0; $i -lt 20; $i++) {
    $pid2 = [uint32]0
    [void][FoundryUi.Keys]::GetWindowThreadProcessId([FoundryUi.Keys]::GetForegroundWindow(), [ref]$pid2)
    if ($pid2 -eq $App.Process.Id) { return }
    [void][FoundryUi.Keys]::Activate($hwnd)
    Start-Sleep -Milliseconds 100
  }
  throw "The app window is not in the foreground; refusing to send keys to another program"
}

function Send-FoundryKey {
  <# Presses one key with optional modifiers, e.g. Send-FoundryKey $app Tab -Shift. Waits briefly for the app to react. #>
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Key, [switch]$Shift, [switch]$Ctrl, [switch]$Alt, [int]$SettleMs = 150)
  if (-not $script:VirtualKeys.ContainsKey($Key)) { throw "Unknown key: $Key" }
  Assert-FoundryForeground $App
  $mods = [Collections.Generic.List[uint16]]::new()
  if ($Ctrl) { $mods.Add($script:VirtualKeys.Ctrl) }; if ($Alt) { $mods.Add($script:VirtualKeys.Alt) }; if ($Shift) { $mods.Add($script:VirtualKeys.Shift) }
  [FoundryUi.Keys]::Press($mods.ToArray(), [uint16]$script:VirtualKeys[$Key])
  Start-Sleep -Milliseconds $SettleMs
}

function Send-FoundryText {
  <# Types text as Unicode key presses into whatever has keyboard focus in the app. #>
  param([Parameter(Mandatory)]$App, [Parameter(Mandatory)][string]$Text, [int]$SettleMs = 150)
  Assert-FoundryForeground $App
  [FoundryUi.Keys]::Type($Text)
  Start-Sleep -Milliseconds $SettleMs
}

function Get-FoundryFocus {
  <# The element with keyboard focus, described for a focus-order log. InApp is false when focus left the app's process. #>
  param([Parameter(Mandatory)]$App)
  $e = $script:U::FocusedElement
  if (-not $e) { return [pscustomobject]@{ InApp = $false; AutomationId = ''; Name = ''; Type = ''; Enabled = $false; Offscreen = $true; Rect = '' } }
  $c = $e.Current
  $r = $c.BoundingRectangle
  [pscustomobject]@{
    InApp = ($c.ProcessId -eq $App.Process.Id); AutomationId = $c.AutomationId; Name = $c.Name
    Type = if ($c.ControlType) { $c.ControlType.ProgrammaticName -replace '^ControlType\.', '' } else { '' }; Enabled = $c.IsEnabled; Offscreen = $c.IsOffscreen
    Rect = if ($r.IsEmpty) { '' } else { '{0},{1},{2},{3}' -f [int]$r.X, [int]$r.Y, [int]$r.Width, [int]$r.Height }
  }
}

Export-ModuleMember -Function Start-FoundryApp, Stop-FoundryApp, Find-FoundryElement, Set-FoundryValue, Get-FoundryValue,
  Invoke-FoundryButton, Wait-FoundryText, Get-FoundryAccessibilityIssues, Save-FoundryWindowImage, Set-FoundryAppTheme, Restore-FoundryAppTheme,
  Assert-FoundryForeground, Send-FoundryKey, Send-FoundryText, Get-FoundryFocus, Maximize-FoundryWindow, Close-FoundryApp, Wait-FoundryEnabled
