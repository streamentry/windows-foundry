param([string]$Exe, [string]$OutFolder, [string]$Seeds = '1,2,3,4,5', [int]$Pad = 0)
# Manual drive tool (not run by CI): needs an interactive desktop. For each seed it opens secret-window.ps1, then drives
# Bug Report Capsule through UI Automation: fill in the report, refresh and pick the window, capture a step, mask the four
# red "secret" blocks by typing x,y,width,height and pressing Add mask (the keyboard route; drag is covered by
# RedactionRegressionTests), export the bundle. It then unzips the bundle and counts the fixture's exact red and green
# pixels. -Pad grows (or, negative, shrinks) every mask: -Pad -3 is a control that must show red pixels.
# Every window and process it starts is closed at the end.
$ErrorActionPreference = 'Stop'
Add-Type -Namespace W -Name Native -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
[DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out R r, int s);
[DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
'@
[W.Native]::SetProcessDpiAwarenessContext([IntPtr]::new(-4)) | Out-Null  # physical pixels, as captured
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.IO.Compression.FileSystem
$U = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.TreeScope]; $P = [Windows.Automation.PropertyCondition]
$fixture = Join-Path $PSScriptRoot 'secret-window.ps1'
function Find-One($prop, $value) { for ($i = 0; $i -lt 50; $i++) { $e = $win.FindFirst($T::Descendants, $P::new($prop, $value)); if ($e) { return $e }; Start-Sleep -Milliseconds 200 }; throw "not found: $value" }
function ById($id) { Find-One $U::AutomationIdProperty $id }
function Set-Val($id, $v) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($v) }
function Invoke-El($e) { $e.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Get-Status { (ById 'Status').Current.Name }

New-Item -ItemType Directory -Force $OutFolder | Out-Null
$app = Start-Process $Exe -PassThru
try {
  $win = $null; for ($i = 0; $i -lt 60 -and -not $win; $i++) { Start-Sleep -Milliseconds 300; $win = $U::RootElement.FindFirst($T::Children, $P::new($U::ProcessIdProperty, $app.Id)) }
  if (-not $win) { throw 'app window did not appear' }
  Set-Val 'ReportTitle' 'Save button does nothing'; Set-Val 'Steps' "1. Open the form`n2. Click Save"; Set-Val 'Expected' 'Saved'; Set-Val 'Actual' 'Nothing happens'
  foreach ($seed in ($Seeds -split ',' | ForEach-Object { [int]$_ })) {
    $tsv = Join-Path $env:TEMP "wf-secret-$seed.tsv"; if (Test-Path $tsv) { Remove-Item $tsv }
    $fx = Start-Process powershell -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$fixture`" -Seed $seed" -PassThru -WindowStyle Hidden
    try {
      for ($i = 0; $i -lt 50 -and -not (Test-Path $tsv); $i++) { Start-Sleep -Milliseconds 200 }
      Start-Sleep -Milliseconds 400
      $hwnd = (Get-Process -Id $fx.Id).MainWindowHandle
      $f = New-Object W.Native+R; [W.Native]::DwmGetWindowAttribute($hwnd, 9, [ref]$f, 16) | Out-Null  # visible frame, physical pixels
      $rows = Import-Csv $tsv -Delimiter "`t" -Header kind, x, y, w, h
      # Captured pixels = screen rectangle minus the window's visible frame origin.
      $secrets = @($rows | Where-Object kind -eq 'secret' | ForEach-Object { [pscustomobject]@{ X = [int]$_.x - $f.L - $Pad; Y = [int]$_.y - $f.T - $Pad; W = [int]$_.w + 2 * $Pad; H = [int]$_.h + 2 * $Pad } })

      Invoke-El (Find-One $U::NameProperty 'Refresh windows'); Start-Sleep -Milliseconds 500
      $combo = ById 'WindowList'
      $combo.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 400
      $item = $combo.FindFirst($T::Descendants, $P::new($U::NameProperty, "WF Secret Fixture $seed"))
      if (-not $item) { throw 'fixture window not listed' }
      $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 300
      $combo.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
      Set-Val 'Caption' "Seed $seed form after Save"
      Invoke-El (ById 'CaptureButton'); Start-Sleep -Milliseconds 1500
      "  capture: $(Get-Status)"
      foreach ($r in $secrets) { Set-Val 'MaskText' ('{0},{1},{2},{3}' -f $r.X, $r.Y, $r.W, $r.H); Invoke-El (ById 'AddMask'); Start-Sleep -Milliseconds 200; "  mask: $(Get-Status)" }
      $zipPath = Join-Path $OutFolder ("seed-$seed-" + [guid]::NewGuid().ToString('N').Substring(0, 8) + '.zip')
      Set-Val 'BundlePath' $zipPath
      Invoke-El (ById 'ExportButton'); Start-Sleep -Milliseconds 2500
      $status = Get-Status
      if (-not (Test-Path $zipPath)) { "[seed $seed] no bundle: $status" }
      else {
        $x = Join-Path $OutFolder ("x-seed-$seed"); if (Test-Path $x) { Remove-Item -Recurse $x }; [IO.Compression.ZipFile]::ExtractToDirectory($zipPath, $x)
        $png = Get-ChildItem (Join-Path $x 'steps') -Filter *.png | Sort-Object Name | Select-Object -Last 1
        $bmp = [Drawing.Bitmap]::new($png.FullName)
        try {
          $data = $bmp.LockBits([Drawing.Rectangle]::new(0, 0, $bmp.Width, $bmp.Height), 'ReadOnly', [Drawing.Imaging.PixelFormat]::Format32bppArgb)
          $bytes = [byte[]]::new($data.Stride * $bmp.Height); [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length); $bmp.UnlockBits($data)
          $red = 0; $green = 0
          for ($i = 0; $i -lt $bytes.Length; $i += 4) {
            $bb = $bytes[$i]; $gg = $bytes[$i + 1]; $rr = $bytes[$i + 2]
            if ($rr -ge 250 -and $gg -le 5 -and $bb -le 5) { $red++ } elseif ($gg -ge 250 -and $rr -le 5 -and $bb -le 5) { $green++ }  # the fixture's exact colours
          }
          $k = $rows | Where-Object kind -eq 'keep'
          "[seed $seed] $($bmp.Width)x$($bmp.Height) $($png.Name); secret (red) pixels: $red; keep (green) pixels: $green of $([int]$k.w * [int]$k.h); entries: $((Get-ChildItem $x -Recurse -File | ForEach-Object { $_.FullName.Substring($x.Length + 1) }) -join ', ') | $status"
        } finally { $bmp.Dispose() }
      }
    } finally { Stop-Process -Id $fx.Id -ErrorAction SilentlyContinue }
  }
  $all = $win.FindAll($T::Descendants, [Windows.Automation.Condition]::TrueCondition)
  "unnamed buttons/edits/combos: " + ((@($all | Where-Object { $_.Current.ControlType.ProgrammaticName -match 'Button|Edit|ComboBox' -and -not $_.Current.Name.Trim() }) | ForEach-Object { $_.Current.AutomationId }) -join ',')
} finally { Stop-Process -Id $app.Id -ErrorAction SilentlyContinue }
