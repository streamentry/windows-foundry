# DPI scale helpers for UI drives that check 150% and 200% scale on a Windows runner.
# The scale calls are the display-config functions the Settings app uses: QueryDisplayConfig, then
# DisplayConfigGetDeviceInfo and DisplayConfigSetDeviceInfo with the DPI-scale device types -3 (get) and -4 (set).
# Those device types are not in the public SDK headers, so the packet layouts below are written out byte by byte.
# No administrator rights are needed. Windows stores the scale as a step in the table Settings offers (100 to 500
# percent) counted relative to the display's recommended scale; minScaleRel is the number of steps from the
# recommended scale down to 100 percent.
# Import with: Import-Module (Join-Path $repo 'tools/uitest/FoundryDisplay.psm1') -Force
Set-StrictMode -Version Latest

if (-not ('FoundryUi.Display' -as [type])) {
Add-Type -Namespace FoundryUi -Name Display -MemberDefinition @'
const uint QdcOnlyActivePaths = 2;
const int PathInfoSize = 72, ModeInfoSize = 64, PathActive = 1;
const int GetDpiScaleType = -3, SetDpiScaleType = -4;

[StructLayout(LayoutKind.Sequential)] public struct WorkRect { public int Left, Top, Right, Bottom; }

[DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPaths, out uint numModes);
[DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint numPaths, byte[] paths, ref uint numModes, byte[] modes, IntPtr topologyId);
[DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(byte[] packet);
[DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo(byte[] packet);
[DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, out WorkRect rect, uint winIni);
[DllImport("user32.dll")] static extern int GetSystemMetrics(int index);

// The raw 72-byte entry of the first active display path. Its source adapter LUID is at offset 0, the source id at 8
// and the path flags at 68.
static byte[] FirstActivePath() {
  uint numPaths, numModes;
  int rc = GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out numPaths, out numModes);
  if (rc != 0) throw new InvalidOperationException("GetDisplayConfigBufferSizes returned " + rc);
  byte[] paths = new byte[(int)numPaths * PathInfoSize];
  byte[] modes = new byte[(int)numModes * ModeInfoSize];
  rc = QueryDisplayConfig(QdcOnlyActivePaths, ref numPaths, paths, ref numModes, modes, IntPtr.Zero);
  if (rc != 0) throw new InvalidOperationException("QueryDisplayConfig returned " + rc);
  for (int i = 0; i < (int)numPaths; i++) {
    byte[] entry = new byte[PathInfoSize];
    Array.Copy(paths, i * PathInfoSize, entry, 0, PathInfoSize);
    if ((BitConverter.ToUInt32(entry, 68) & PathActive) != 0) return entry;
  }
  throw new InvalidOperationException("No active display path");
}

// Returns { status, minScaleRel, curScaleRel, maxScaleRel } for the first active display.
public static int[] GetDpiScale() {
  byte[] path = FirstActivePath();
  byte[] packet = new byte[32];
  BitConverter.GetBytes(GetDpiScaleType).CopyTo(packet, 0);
  BitConverter.GetBytes((uint)32).CopyTo(packet, 4);
  Array.Copy(path, 0, packet, 8, 8);
  Array.Copy(path, 8, packet, 16, 4);
  int status = DisplayConfigGetDeviceInfo(packet);
  return new int[] { status, BitConverter.ToInt32(packet, 20), BitConverter.ToInt32(packet, 24), BitConverter.ToInt32(packet, 28) };
}

// Sets the scale to scaleRel steps from the recommended scale. Returns the status (0 means success).
public static int SetDpiScaleRel(int scaleRel) {
  byte[] path = FirstActivePath();
  byte[] packet = new byte[24];
  BitConverter.GetBytes(SetDpiScaleType).CopyTo(packet, 0);
  BitConverter.GetBytes((uint)24).CopyTo(packet, 4);
  Array.Copy(path, 0, packet, 8, 8);
  Array.Copy(path, 8, packet, 16, 4);
  BitConverter.GetBytes(scaleRel).CopyTo(packet, 20);
  return DisplayConfigSetDeviceInfo(packet);
}

// Display modes. A DEVMODE is 220 bytes; these offsets are dmSize, dmFields, dmBitsPerPel, dmPelsWidth, dmPelsHeight
// and dmDisplayFrequency.
const int EnumCurrentSettings = -1, CdsTest = 0x00000002;
const int DmBitsPerPel = 0x00040000, DmPelsWidth = 0x00080000, DmPelsHeight = 0x00100000, DmDisplayFrequency = 0x00400000;
const int DevModeSize = 220, OffDmSize = 68, OffFields = 72, OffBitsPerPel = 168, OffPelsWidth = 172, OffPelsHeight = 176, OffDisplayFrequency = 184;

[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string deviceName, int modeNum, byte[] devMode);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string deviceName, byte[] devMode, IntPtr hwnd, uint flags, IntPtr lParam);

static byte[] BlankDevMode() {
  byte[] d = new byte[DevModeSize];
  BitConverter.GetBytes((short)DevModeSize).CopyTo(d, OffDmSize);
  return d;
}

// Width, height, bits per pixel and frequency of a DEVMODE.
public static int[] ModeOf(byte[] d) {
  return new int[] { BitConverter.ToInt32(d, OffPelsWidth), BitConverter.ToInt32(d, OffPelsHeight), BitConverter.ToInt32(d, OffBitsPerPel), BitConverter.ToInt32(d, OffDisplayFrequency) };
}

// The current DEVMODE of the primary display. Keep it to restore the mode with RestoreMode.
public static byte[] SaveCurrentMode() {
  byte[] d = BlankDevMode();
  if (!EnumDisplaySettingsW(null, EnumCurrentSettings, d)) throw new InvalidOperationException("EnumDisplaySettings failed for the current mode");
  return d;
}

// Every mode the primary display lists, each as { width, height, bits per pixel, frequency }.
public static int[][] Modes() {
  var list = new System.Collections.Generic.List<int[]>();
  for (int i = 0; i < 1000; i++) {
    byte[] d = BlankDevMode();
    if (!EnumDisplaySettingsW(null, i, d)) break;
    list.Add(ModeOf(d));
  }
  return list.ToArray();
}

// Changes the primary display to width x height at 32 bits per pixel, for this session only (nothing is written to the
// registry). Returns the status; 0 means success. With test set, the display only checks that it accepts the mode.
public static int ChangeMode(int width, int height, bool test) {
  for (int i = 0; i < 1000; i++) {
    byte[] d = BlankDevMode();
    if (!EnumDisplaySettingsW(null, i, d)) break;
    int[] m = ModeOf(d);
    if (m[0] != width || m[1] != height || m[2] != 32) continue;
    BitConverter.GetBytes(DmPelsWidth | DmPelsHeight | DmBitsPerPel | DmDisplayFrequency).CopyTo(d, OffFields);
    return ChangeDisplaySettingsExW(null, d, IntPtr.Zero, test ? (uint)CdsTest : 0u, IntPtr.Zero);
  }
  return -1;   // not a listed mode
}

// Puts back a DEVMODE from SaveCurrentMode. Returns the status; 0 means success.
public static int RestoreMode(byte[] saved) {
  byte[] d = (byte[])saved.Clone();
  BitConverter.GetBytes(DmPelsWidth | DmPelsHeight | DmBitsPerPel | DmDisplayFrequency).CopyTo(d, OffFields);
  return ChangeDisplaySettingsExW(null, d, IntPtr.Zero, 0u, IntPtr.Zero);
}

// The primary work area in physical pixels: left, top, right, bottom.
public static int[] WorkArea() {
  WorkRect r;
  if (!SystemParametersInfo(0x0030, 0, out r, 0)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  return new int[] { r.Left, r.Top, r.Right, r.Bottom };
}

// The primary screen size in pixels: width, height.
public static int[] Screen() { return new int[] { GetSystemMetrics(0), GetSystemMetrics(1) }; }
'@
}

# The percentages Settings offers, in order. The API moves between them in steps.
$script:DpiSteps = @(100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500)

function Get-FoundryDpiScale {
  <# The primary display's DPI scale as a percentage, with the relative values the API reports. #>
  $r = [FoundryUi.Display]::GetDpiScale()
  if ($r[0] -ne 0) { throw "The display does not report its DPI scale (DisplayConfigGetDeviceInfo returned $($r[0]))." }
  $recommendedIndex = -$r[1]   # minScaleRel is the number of steps from the recommended scale down to 100 percent
  [pscustomobject]@{
    Percent     = $script:DpiSteps[$recommendedIndex + $r[2]]
    Recommended = $script:DpiSteps[$recommendedIndex]
    MinRel      = $r[1]
    CurRel      = $r[2]
    MaxRel      = $r[3]
  }
}

function Set-FoundryDpiScale {
  <# Sets the primary display's DPI scale to a Settings percentage and waits until the API reports it. Returns the
     previous percentage, so a caller can restore it in a finally block. Throws when the display does not allow it. #>
  param([Parameter(Mandatory)][ValidateSet(100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500)][int]$Percent)
  $before = Get-FoundryDpiScale
  if ($before.Percent -eq $Percent) { return $before.Percent }
  $rel = [Array]::IndexOf($script:DpiSteps, $Percent) + $before.MinRel   # steps from the recommended scale
  if ($rel -lt $before.MinRel -or $rel -gt $before.MaxRel) {
    $low = $script:DpiSteps[-$before.MinRel]
    $high = $script:DpiSteps[-$before.MinRel + $before.MaxRel]
    throw "$Percent% is outside this display's range ($low% to $high%)."
  }
  $status = [FoundryUi.Display]::SetDpiScaleRel($rel)
  if ($status -ne 0) { throw "DisplayConfigSetDeviceInfo returned $status when setting $Percent%." }
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while ((Get-FoundryDpiScale).Percent -ne $Percent) {
    if ($clock.ElapsedMilliseconds -gt 10000) { throw "The display reports $((Get-FoundryDpiScale).Percent)% after setting $Percent%." }
    Start-Sleep -Milliseconds 200
  }
  $before.Percent
}

function Get-FoundryDisplayModes {
  <# Every display mode the primary display lists, with its width, height, bits per pixel and frequency. #>
  foreach ($m in [FoundryUi.Display]::Modes()) {
    [pscustomobject]@{ Width = $m[0]; Height = $m[1]; BitsPerPixel = $m[2]; Frequency = $m[3] }
  }
}

function Set-FoundryDisplayMode {
  <# Changes the primary display to Width x Height at 32 bits per pixel for this session only. Returns an object whose
     Saved property restores the previous mode with Restore-FoundryDisplayMode. Throws when the display refuses it. #>
  param([Parameter(Mandatory)][int]$Width, [Parameter(Mandatory)][int]$Height)
  $saved = [FoundryUi.Display]::SaveCurrentMode()
  $status = [FoundryUi.Display]::ChangeMode($Width, $Height, $false)
  if ($status -ne 0) { throw "ChangeDisplaySettingsEx returned $status for ${Width}x$Height." }
  $now = [FoundryUi.Display]::ModeOf([FoundryUi.Display]::SaveCurrentMode())
  if ($now[0] -ne $Width -or $now[1] -ne $Height) { throw "The display reports $($now[0])x$($now[1]) after the change to ${Width}x$Height." }
  [pscustomobject]@{ Saved = $saved; Previous = ([FoundryUi.Display]::ModeOf($saved)) -join 'x' }
}

function Restore-FoundryDisplayMode {
  <# Restores the mode that Set-FoundryDisplayMode returned. Throws when the display refuses it. #>
  param([Parameter(Mandatory)]$Change)
  $status = [FoundryUi.Display]::RestoreMode($Change.Saved)
  if ($status -ne 0) { throw "ChangeDisplaySettingsEx returned $status when restoring the mode." }
}

Export-ModuleMember -Function Get-FoundryDpiScale, Set-FoundryDpiScale, Get-FoundryDisplayModes, Set-FoundryDisplayMode, Restore-FoundryDisplayMode
