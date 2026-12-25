<#
Release checklist item 4 (docs/releases/file-organizer.md): light theme, dark theme and high contrast.

Launches the published Invoice Inbox exe with four invoices read (list filled, confirm form open) in each mode and:
  - Light and Dark: sets the per-user app theme, then checks that the window follows it (median luminance of the
    window image above 0.75 in Light, below 0.25 in Dark). A window that forces a theme or paints a fixed background
    fails here.
  - HighContrast, once for each of Windows' four high contrast schemes (High Contrast Black, High Contrast White,
    High Contrast #1 and High Contrast #2): turns on high contrast with that scheme (SystemParametersInfo
    SPI_SETHIGHCONTRAST, a per-user setting, no admin). It first checks that the scheme applied: the window and window
    text system colors must equal the Window and WindowText values in that scheme's theme file under
    %WINDIR%\Resources\Ease of Access Themes. Then it reads the system colors it set, and checks that the window is
    drawn only in those colors: a pixel counts
    as on-palette when it is within a small distance of a system color or of a blend of two (anti-aliased text).
    Fixed colors in XAML or code (an accent green, a gray hint) show up as off-palette pixels. Fails when more than
    -MaxOffPalette of the window's pixels are off-palette, or are in filled areas (a 3x3 block of one color) whose
    color is not itself a system color (within 8). Anti-aliased text edges are never such blocks; a pale fixed tint
    would otherwise pass as a blend of white and gray.
  - Every mode: lists interactive controls without an accessible name (must be none), checks that the confirm
    form shows its title and all five fields inside the panel with focus in the form, and saves a PNG.
Restores the app theme and high contrast setting it found, in a finally block.

It changes a Windows display setting while it runs, so it refuses to run outside GitHub Actions unless
-AllowSystemChanges is given. It does not send keys or mouse input; it uses UI Automation patterns only.

Usage: pwsh -File themes.ps1 -Exe <FileOrganizer.App.exe> [-Out <folder>] [-AllowSystemChanges]
Exit code 0 means every check passed; the summary is written to <Out>\themes.json.
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = $(if ($env:GITHUB_WORKSPACE) { Join-Path $env:GITHUB_WORKSPACE 'ui-capture\file-organizer\themes' } else { Join-Path ([IO.Path]::GetTempPath()) 'invoice-themes-ui' }),
  [double]$MaxOffPalette = 0.005,
  [switch]$AllowSystemChanges
)
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS -and -not $AllowSystemChanges) { throw 'This script switches Windows high contrast on and off. Run it on GitHub Actions, or pass -AllowSystemChanges.' }
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

Add-Type -Namespace InvoiceThemes -Name Native -ReferencedAssemblies System.Collections -MemberDefinition @'
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
public struct HIGHCONTRAST { public uint cbSize; public uint dwFlags; public IntPtr lpszDefaultScheme; }
[DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
static extern bool SystemParametersInfo(uint action, uint param, ref HIGHCONTRAST value, uint winIni);
[DllImport("user32.dll")] public static extern uint GetSysColor(int index);
const uint SPI_GETHIGHCONTRAST = 0x42, SPI_SETHIGHCONTRAST = 0x43, HCF_HIGHCONTRASTON = 1, SPIF_SENDCHANGE = 2;

public static bool IsHighContrast() {
  var hc = new HIGHCONTRAST { cbSize = (uint)Marshal.SizeOf(typeof(HIGHCONTRAST)) };
  if (!SystemParametersInfo(SPI_GETHIGHCONTRAST, hc.cbSize, ref hc, 0)) throw new InvalidOperationException("SystemParametersInfo failed: " + Marshal.GetLastWin32Error());
  return (hc.dwFlags & HCF_HIGHCONTRASTON) != 0;
}
public static void SetHighContrast(bool on, string scheme) {
  var hc = new HIGHCONTRAST { cbSize = (uint)Marshal.SizeOf(typeof(HIGHCONTRAST)) };
  if (!SystemParametersInfo(SPI_GETHIGHCONTRAST, hc.cbSize, ref hc, 0)) throw new InvalidOperationException("SystemParametersInfo failed: " + Marshal.GetLastWin32Error());
  IntPtr name = on && scheme != null ? Marshal.StringToHGlobalUni(scheme) : IntPtr.Zero;
  try {
    hc.dwFlags = on ? (hc.dwFlags | HCF_HIGHCONTRASTON) : (hc.dwFlags & ~HCF_HIGHCONTRASTON);
    if (name != IntPtr.Zero) hc.lpszDefaultScheme = name;
    if (!SystemParametersInfo(SPI_SETHIGHCONTRAST, hc.cbSize, ref hc, SPIF_SENDCHANGE)) throw new InvalidOperationException("SystemParametersInfo failed: " + Marshal.GetLastWin32Error());
  } finally { if (name != IntPtr.Zero) Marshal.FreeHGlobal(name); }
}

static int Px(byte[] p, int i) { return (p[i + 2] << 16) | (p[i + 1] << 8) | p[i]; }   // BGRA -> 0xRRGGBB

// Distance from colour c to the segment a..b in RGB space.
static double SegmentDistance(int c, int a, int b) {
  double cr = c >> 16 & 255, cg = c >> 8 & 255, cb = c & 255, ar = a >> 16 & 255, ag = a >> 8 & 255, ab = a & 255;
  double dr = (b >> 16 & 255) - ar, dg = (b >> 8 & 255) - ag, db = (b & 255) - ab;
  double len = dr * dr + dg * dg + db * db, t = 0;
  if (len > 0) t = Math.Max(0, Math.Min(1, ((cr - ar) * dr + (cg - ag) * dg + (cb - ab) * db) / len));
  double er = cr - (ar + t * dr), eg = cg - (ag + t * dg), eb = cb - (ab + t * db);
  return Math.Sqrt(er * er + eg * eg + eb * eb);
}

// Median relative luminance (0..1) of an image.
// p holds BGRA pixels, 4 bytes each, read by Read-Pixels.
public static double MedianLuminance(byte[] p) {
  int n = p.Length / 4;
  var hist = new int[256];
  for (int i = 0; i < n * 4; i += 4) hist[(int)Math.Round(0.2126 * p[i + 2] + 0.7152 * p[i + 1] + 0.0722 * p[i])]++;
  int seen = 0;
  for (int v = 0; v < 256; v++) { seen += hist[v]; if (seen * 2 >= n) return v / 255.0; }
  return 1;
}

// Filled areas in a colour that is not a palette colour itself (within tolerance). A pixel is in a filled area when
// its 3x3 neighbourhood is one colour; anti-aliased text edges never are, a painted background or tint always is.
// A pale fixed tint would otherwise pass the blend rule as a mix of white and gray. Returns the share of such pixels
// in the image and the most common colours.
public static object[] FilledOffPalette(byte[] p, int width, int[] palette, double tolerance) {
  int n = p.Length / 4, height = n / width, filled = 0;
  var verdict = new System.Collections.Generic.Dictionary<int, bool>();
  var off = new System.Collections.Generic.Dictionary<int, int>();
  for (int y = 1; y < height - 1; y++)
    for (int x = 1; x < width - 1; x++) {
      int c = Px(p, (y * width + x) * 4);
      bool same = true;
      for (int dy = -1; dy <= 1 && same; dy++)
        for (int dx = -1; dx <= 1 && same; dx++) same = Px(p, ((y + dy) * width + x + dx) * 4) == c;
      if (!same) continue;
      bool ok;
      if (!verdict.TryGetValue(c, out ok)) {
        ok = false;
        foreach (var q in palette) if (SegmentDistance(c, q, q) <= tolerance) { ok = true; break; }
        verdict[c] = ok;
      }
      if (!ok) { filled++; int k; off.TryGetValue(c, out k); off[c] = k + 1; }
    }
  var sorted = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, int>>(off);
  sorted.Sort((l, r) => r.Value.CompareTo(l.Value));
  var top = new System.Collections.Generic.List<string>();
  for (int t = 0; t < sorted.Count && t < 8; t++) top.Add(string.Format("#{0:X6} x{1}", sorted[t].Key, sorted[t].Value));
  return new object[] { (double)filled / n, string.Join(", ", top) };
}

// Share of pixels that are not a palette colour or a blend of two, and the most common such colours.
public static object[] OffPalette(byte[] p, int[] palette, double tolerance) {
  int n = p.Length / 4;
  var verdict = new System.Collections.Generic.Dictionary<int, bool>();
  var off = new System.Collections.Generic.Dictionary<int, int>();
  int offCount = 0;
  for (int i = 0; i < n * 4; i += 4) {
    int c = Px(p, i);
    bool ok;
    if (!verdict.TryGetValue(c, out ok)) {
      ok = false;
      for (int a = 0; a < palette.Length && !ok; a++)
        for (int b = a; b < palette.Length && !ok; b++)
          ok = SegmentDistance(c, palette[a], palette[b]) <= tolerance;
      verdict[c] = ok;
    }
    if (!ok) { offCount++; int k; off.TryGetValue(c, out k); off[c] = k + 1; }
  }
  var top = new System.Collections.Generic.List<string>();
  var sorted = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, int>>(off);
  sorted.Sort((x, y) => y.Value.CompareTo(x.Value));
  for (int t = 0; t < sorted.Count && t < 8; t++) top.Add(string.Format("#{0:X6} x{1}", sorted[t].Key, sorted[t].Value));
  return new object[] { (double)offCount / n, string.Join(", ", top) };
}
'@

function Read-Pixels([string]$path) {
  <# The image's pixels as a packed BGRA byte array (System.Drawing is loaded by FoundryUi.psm1). #>
  $bmp = [Drawing.Bitmap]::new($path)
  try {
    $data = $bmp.LockBits([Drawing.Rectangle]::new(0, 0, $bmp.Width, $bmp.Height), [Drawing.Imaging.ImageLockMode]::ReadOnly, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
      $row = $bmp.Width * 4
      $bytes = [byte[]]::new($row * $bmp.Height)
      for ($y = 0; $y -lt $bmp.Height; $y++) { [Runtime.InteropServices.Marshal]::Copy([IntPtr]::Add($data.Scan0, $y * $data.Stride), $bytes, $y * $row, $row) }
      , $bytes
    } finally { $bmp.UnlockBits($data) }
  } finally { $bmp.Dispose() }
}

$sandbox = Join-Path ([IO.Path]::GetTempPath()) ('invoice-themes-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$inbox = Join-Path $sandbox 'inbox'
New-Item -ItemType Directory -Force -Path $inbox | Out-Null
$inbox = (Get-Item $inbox).FullName
foreach ($i in 1..4) {
  $supplier = if ($i -eq 2) { '' } else { "Supplier: Theme Check Supplier`n" }
  [IO.File]::WriteAllText((Join-Path $inbox "invoice-$i.txt"), "${supplier}Invoice ID: TH-$i`nDate: 2026-11-0$($i + 2)`nCurrency: EUR`nTotal: 42.50`n")
}

$sha = [Security.Cryptography.SHA256]::Create()
$stateRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'WindowsFoundry\file-organizer'
$memory = Join-Path $stateRoot 'supplier-memory.tsv'
$memoryBefore = if ([IO.File]::Exists($memory)) { [IO.File]::ReadAllBytes($memory) } else { $null }

function Open-Invoices($theme) {
  $app = Start-FoundryApp -Exe $Exe
  $app.Window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([Windows.Automation.WindowVisualState]::Maximized)
  Set-FoundryValue $app 'Folder' $inbox
  Invoke-FoundryButton $app 'Invoices'
  [void](Find-FoundryElement $app 'ConfirmButton' -TimeoutMs 30000)
  [void](Wait-FoundryText $app 'ConfirmTitle' '\S')
  Start-Sleep -Seconds 1   # let the list and form finish layout before the capture
  $app
}

# System colours high contrast themes set (GetSysColor indexes): window, window text, highlight, highlight text,
# button face, button text, gray text, hot light (links), captions and frames.
$sysColorIndexes = 5, 8, 13, 14, 15, 18, 17, 26, 2, 9, 3, 19, 6, 10, 11, 16, 20, 21, 22, 4, 7, 1
function Get-Palette {
  $set = [Collections.Generic.HashSet[int]]::new()
  foreach ($i in $sysColorIndexes) {
    $bgr = [InvoiceThemes.Native]::GetSysColor($i)
    [void]$set.Add([int](($bgr -band 0xFF) -shl 16 -bor ($bgr -band 0xFF00) -bor (($bgr -shr 16) -band 0xFF)))
  }
  [int[]]@($set)
}

# The four Windows high contrast schemes, by the display names Windows uses. Each theme file in
# %WINDIR%\Resources\Ease of Access Themes lists the system colors its scheme applies.
$highContrastSchemes = @(
  @{ Name = 'High Contrast Black'; Theme = 'hcblack.theme'; Image = 'highcontrast.png' }
  @{ Name = 'High Contrast White'; Theme = 'hcwhite.theme'; Image = 'highcontrast-white.png' }
  @{ Name = 'High Contrast #1'; Theme = 'hc1.theme'; Image = 'highcontrast-1.png' }
  @{ Name = 'High Contrast #2'; Theme = 'hc2.theme'; Image = 'highcontrast-2.png' }
)
# Light and Dark, then each high contrast scheme. Kind selects the check; Name is the label in the summary.
$modes = @(@{ Name = 'Light'; Kind = 'Light'; Image = 'light.png' }, @{ Name = 'Dark'; Kind = 'Dark'; Image = 'dark.png' })
foreach ($s in $highContrastSchemes) { $modes += @{ Name = $s.Name; Kind = 'HighContrast'; Scheme = $s.Name; Theme = $s.Theme; Image = $s.Image } }

function Get-SysColorRgb([int]$index) {
  <# A system color as 0xRRGGBB; GetSysColor returns 0x00BBGGRR. #>
  $bgr = [InvoiceThemes.Native]::GetSysColor($index)
  [int]((($bgr -band 0xFF) -shl 16) -bor ($bgr -band 0xFF00) -bor (($bgr -shr 16) -band 0xFF))
}

function Get-SchemeColors([string]$themeFile) {
  <# Window and WindowText of a high contrast theme file, as 0xRRGGBB. The file lists them in its
     [Control Panel\Colors] section as "R G B" decimal values. #>
  $path = Join-Path $env:WINDIR "Resources\Ease of Access Themes\$themeFile"
  if (-not [IO.File]::Exists($path)) { throw "High contrast theme file not found: $path" }
  $found = @{}
  $inColors = $false
  foreach ($line in [IO.File]::ReadAllLines($path)) {
    if ($line -match '^\[') { $inColors = ($line -eq '[Control Panel\Colors]'); continue }
    if ($inColors -and $line -match '^(Window|WindowText)=(\d+) (\d+) (\d+)\s*$') {
      $found[$Matches[1]] = ([int]$Matches[2] -shl 16) -bor ([int]$Matches[3] -shl 8) -bor [int]$Matches[4]
    }
  }
  if (-not $found.ContainsKey('Window') -or -not $found.ContainsKey('WindowText')) { throw "No Window and WindowText colors in $path" }
  [pscustomobject]@{ Window = [int]$found['Window']; WindowText = [int]$found['WindowText'] }
}

$hcKey = 'HKCU:\Control Panel\Accessibility\HighContrast'
$hcValueNames = 'High Contrast Scheme', 'Previous High Contrast Scheme MUI Value'
function Get-HighContrastValues {
  <# The per-user values Windows keeps for the high contrast scheme: the current scheme, and the previous scheme that
     Windows applies when high contrast turns on again. Each is null when the value is absent. #>
  $item = Get-ItemProperty -Path $hcKey -ErrorAction SilentlyContinue
  $values = [ordered]@{}
  foreach ($name in $hcValueNames) {
    $values[$name] = if ($null -ne $item -and $null -ne $item.PSObject.Properties[$name]) { [string]$item.$name } else { $null }
  }
  $values
}
function Set-HighContrastValues($values) {
  <# Writes each value; a null value removes it. #>
  if (-not (Test-Path -Path $hcKey)) { New-Item -Path $hcKey -Force | Out-Null }
  foreach ($name in $hcValueNames) {
    if ($null -eq $values[$name]) { Remove-ItemProperty -Path $hcKey -Name $name -ErrorAction SilentlyContinue }
    else { Set-ItemProperty -Path $hcKey -Name $name -Value $values[$name] }
  }
}

$results = [Collections.Generic.List[object]]::new()
$failures = [Collections.Generic.List[string]]::new()
$themeBefore = $null; $themeChanged = $false
$hcBefore = [InvoiceThemes.Native]::IsHighContrast()
$schemeBefore = Get-HighContrastValues
try {
  foreach ($spec in $modes) {
    $mode = $spec.Name
    $schemeApplied = $null
    $schemeMethod = $null
    $schemeRecorded = $null
    if ($spec.Kind -eq 'HighContrast') {
      # The scheme must be the one asked for: its window and window text colors are the ones its theme file lists.
      $want = Get-SchemeColors $spec.Theme
      # When high contrast turns on, Windows applies the scheme it has recorded for the user (the current one, and the
      # previous one). The first attempt records nothing, as on a new profile, so the scheme named in lpszDefaultScheme
      # applies; the second records the name in both values. The values are written with high contrast off, so Windows
      # cannot overwrite them while it turns off.
      $attempts = @(
        @{ Method = 'clean'; Values = @{ 'High Contrast Scheme' = ''; 'Previous High Contrast Scheme MUI Value' = '' }; Scheme = $spec.Scheme }
        @{ Method = 'named'; Values = @{ 'High Contrast Scheme' = $spec.Scheme; 'Previous High Contrast Scheme MUI Value' = $spec.Scheme }; Scheme = $spec.Scheme }
      )
      $method = $null
      foreach ($attempt in $attempts) {
        [InvoiceThemes.Native]::SetHighContrast($false, $null)
        Start-Sleep -Seconds 1
        Set-HighContrastValues $attempt.Values
        [InvoiceThemes.Native]::SetHighContrast($true, $attempt.Scheme)
        Start-Sleep -Seconds 3
        if (-not [InvoiceThemes.Native]::IsHighContrast()) { throw "${mode}: high contrast did not turn on" }
        if (((Get-SysColorRgb 5) -eq $want.Window) -and ((Get-SysColorRgb 8) -eq $want.WindowText)) { $method = $attempt.Method; break }
      }
      $gotWindow = Get-SysColorRgb 5   # COLOR_WINDOW
      $gotText = Get-SysColorRgb 8     # COLOR_WINDOWTEXT
      $schemeApplied = ($gotWindow -eq $want.Window) -and ($gotText -eq $want.WindowText)
      $schemeMethod = $method
      $schemeRecorded = Get-HighContrastValues
      if (-not $schemeApplied) { $failures.Add(('{0}: the scheme did not apply; window and window text are #{1:X6} and #{2:X6}, its theme file {3} lists #{4:X6} and #{5:X6}' -f $mode, $gotWindow, $gotText, $spec.Theme, $want.Window, $want.WindowText)) }
    } else {
      $before = Set-FoundryAppTheme $spec.Kind
      if (-not $themeChanged) { $themeBefore = $before; $themeChanged = $true }
    }
    $app = Open-Invoices $mode
    try {
      $shot = Save-FoundryWindowImage $app (Join-Path $Out $spec.Image)
      $unnamed = @(Get-FoundryAccessibilityIssues $app)
      # The confirm form must open at its title, with focus still in the form (first empty field or Confirm).
      $panel = (Find-FoundryElement $app 'ConfirmScroll').Current.BoundingRectangle
      $title = (Find-FoundryElement $app 'ConfirmTitle').Current
      $focus = Get-FoundryFocus $app
      $inPanel = { param($c) -not $c.IsOffscreen -and -not $c.BoundingRectangle.IsEmpty -and $c.BoundingRectangle.Top -ge $panel.Top - 1 -and $c.BoundingRectangle.Bottom -le $panel.Bottom + 1 }
      $titleShown = & $inPanel $title
      # Every value to confirm must be fully visible with the title, so nobody confirms a total they cannot see.
      $hiddenFields = @('SupplierBox', 'IdBox', 'DateBox', 'CurrencyBox', 'TotalBox' | Where-Object { -not (& $inPanel (Find-FoundryElement $app $_).Current) })
      $entry = [ordered]@{ mode = $mode; schemeApplied = $schemeApplied; schemeMethod = $schemeMethod; schemeRecorded = $schemeRecorded; image = (Split-Path $shot.Path -Leaf); width = $shot.Width; height = $shot.Height; dpi = $shot.Dpi; unnamed = $unnamed.Count; titleShown = $titleShown; hiddenFields = ($hiddenFields -join ' '); focus = $focus.AutomationId }
      if (-not $titleShown) { $failures.Add("${mode}: the confirm form's title is not on screen (title $($title.BoundingRectangle), panel $panel)") }
      if ($hiddenFields.Count) { $failures.Add("${mode}: form fields not fully on screen with the title: $($hiddenFields -join ', ') (panel $panel)") }
      if ($focus.AutomationId -notin 'SupplierBox', 'IdBox', 'DateBox', 'CurrencyBox', 'TotalBox', 'ConfirmButton') { $failures.Add("${mode}: focus is on '$($focus.AutomationId)', not in the confirm form") }
      if ($unnamed.Count) { $failures.Add("${mode}: $($unnamed.Count) control(s) without an accessible name: $(($unnamed | ForEach-Object { "$($_.Type) $($_.AutomationId)" }) -join ', ')") }
      if ($spec.Kind -eq 'HighContrast') {
        $palette = Get-Palette
        $r = [InvoiceThemes.Native]::OffPalette((Read-Pixels $shot.Path), $palette, 24.0)
        $entry.palette = ($palette | ForEach-Object { '#{0:X6}' -f $_ }) -join ' '
        $entry.offPalette = [math]::Round($r[0], 5); $entry.topOffPalette = $r[1]
        $f = [InvoiceThemes.Native]::FilledOffPalette((Read-Pixels $shot.Path), $shot.Width, $palette, 8.0)
        $entry.filledOffPalette = [math]::Round($f[0], 5); $entry.topFilledOffPalette = $f[1]
        if ($f[0] -gt $MaxOffPalette) { $failures.Add("${mode}: $([math]::Round($f[0] * 100, 2))% of pixels are filled areas in colours that are not high contrast colours (limit $($MaxOffPalette * 100)%): $($f[1])") }
        if ($r[0] -gt $MaxOffPalette) { $failures.Add("${mode}: $([math]::Round($r[0] * 100, 2))% of pixels are not high contrast colours (limit $($MaxOffPalette * 100)%): $($r[1])") }
      } else {
        $lum = [InvoiceThemes.Native]::MedianLuminance((Read-Pixels $shot.Path))
        $entry.medianLuminance = [math]::Round($lum, 3)
        if ($spec.Kind -eq 'Light' -and $lum -lt 0.75) { $failures.Add("Light: median luminance $([math]::Round($lum, 3)); the window does not follow the light theme") }
        if ($spec.Kind -eq 'Dark' -and $lum -gt 0.25) { $failures.Add("Dark: median luminance $([math]::Round($lum, 3)); the window does not follow the dark theme") }
      }
      $results.Add($entry)
      Write-Host (($entry.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ', ')
    } finally { Stop-FoundryApp $app }
  }
} finally {
  try { Set-HighContrastValues $schemeBefore } catch { $failures.Add("the high contrast scheme values could not be restored: $($_.Exception.Message)") }
  if ([InvoiceThemes.Native]::IsHighContrast() -ne $hcBefore) { [InvoiceThemes.Native]::SetHighContrast($hcBefore, $null) }
  if ($themeChanged) { Restore-FoundryAppTheme $themeBefore }
  $memoryChanged = $false
  if ($null -eq $memoryBefore) { if ([IO.File]::Exists($memory)) { Remove-Item $memory; $memoryChanged = $true } }
  elseif (-not [Linq.Enumerable]::SequenceEqual([byte[]]$memoryBefore, [IO.File]::ReadAllBytes($memory))) { [IO.File]::WriteAllBytes($memory, $memoryBefore); $memoryChanged = $true }
  Remove-Item -Recurse -Force $sandbox -ErrorAction SilentlyContinue
}

[ordered]@{
  passed = ($failures.Count -eq 0); failures = @($failures); modes = @($results); supplierMemoryRestored = $memoryChanged; highContrastSchemeBefore = $schemeBefore
  os = [Environment]::OSVersion.VersionString; arch = $env:PROCESSOR_ARCHITECTURE; ranAt = (Get-Date).ToString('o')
} | ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $Out 'themes.json') -Encoding utf8
if ($failures.Count) { $failures | ForEach-Object { Write-Host "FAIL $_" }; exit 1 }
Write-Host "PASS: light, dark and high contrast in $($results.Count) modes (all four schemes)"
