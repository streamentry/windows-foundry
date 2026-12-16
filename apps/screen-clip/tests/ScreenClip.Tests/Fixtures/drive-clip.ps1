param([string]$Exe, [string]$Fixture, [string]$OutFolder, [string]$Seeds = '1,2,3', [int]$Pad = 0)
# For each seed: open the fixture window, drive Bug Report Capsule (list, pick, capture, enter areas, save),
# then unzip the bundle and count red "secret" pixels anywhere in the image and green "keep" pixels left visible.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.IO.Compression.FileSystem
Add-Type -Namespace W -Name Frame -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
[DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out R r, int s);
'@
$U = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.TreeScope]
function ById($id) { for ($i = 0; $i -lt 50; $i++) { $e = $win.FindFirst($T::Descendants, [Windows.Automation.PropertyCondition]::new($U::AutomationIdProperty, $id)); if ($e) { return $e }; Start-Sleep -Milliseconds 200 }; throw "no $id" }
function Set-Val($id, $v) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($v) }
function Invoke-Button($id) { (ById $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }

$app = Start-Process $Exe -PassThru
try {
  $win = $null; for ($i = 0; $i -lt 60 -and -not $win; $i++) { Start-Sleep -Milliseconds 300; $win = $U::RootElement.FindFirst($T::Children, [Windows.Automation.PropertyCondition]::new($U::ProcessIdProperty, $app.Id)) }
  Set-Val 'ReportTitle' 'Save button does nothing'; Set-Val 'Steps' "1. Open the form`n2. Click Save"; Set-Val 'Expected' 'Saved'; Set-Val 'Actual' 'Nothing happens'
  Set-Val 'Folder' $OutFolder
  foreach ($seed in ($Seeds -split ',' | ForEach-Object { [int]$_ })) {
    $tsv = Join-Path $env:TEMP "wf-secret-$seed.tsv"; if (Test-Path $tsv) { Remove-Item $tsv }
    $fx = Start-Process powershell -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$Fixture`" -Seed $seed" -PassThru -WindowStyle Hidden
    try {
      for ($i = 0; $i -lt 50 -and -not (Test-Path $tsv); $i++) { Start-Sleep -Milliseconds 200 }
      Start-Sleep -Milliseconds 400
      $title = "WF Secret Fixture $seed"
      $hwnd = (Get-Process -Id $fx.Id).MainWindowHandle
      $f = New-Object W.Frame+R; [W.Frame]::DwmGetWindowAttribute($hwnd, 9, [ref]$f, 16) | Out-Null
      $rows = Import-Csv $tsv -Delimiter "`t" -Header kind, x, y, w, h
      # Areas in captured pixels = screen rectangle minus the window's visible frame origin.
      $masks = $rows | Where-Object kind -eq 'secret' | ForEach-Object { '{0}, {1}, {2}, {3}' -f ([int]$_.x - $f.L - $Pad), ([int]$_.y - $f.T - $Pad), ([int]$_.w + 2 * $Pad), ([int]$_.h + 2 * $Pad) }
      "  areas sent: $($masks -join ' | ')"
      Invoke-Button 'ListWindows'; Start-Sleep -Milliseconds 800
      $combo = ById 'WindowList'
      $combo.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 400
      $item = $combo.FindFirst($T::Descendants, [Windows.Automation.PropertyCondition]::new($U::NameProperty, "$title  (powershell)"))
      if (-not $item) { throw "fixture window not listed" }
      $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 300
      $combo.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
      Invoke-Button 'CaptureWindow'; Start-Sleep -Milliseconds 600
      "  app says: $((ById 'CaptureInfo').Current.Name)"
      Set-Val 'Masks' ($masks -join "`n")
      $beforeZips = @(Get-ChildItem $OutFolder -Filter *.zip | ForEach-Object Name)
      Invoke-Button 'SaveBundle'; Start-Sleep -Milliseconds 1500
      $status = (ById 'Status').Current.Name
      $zip = Get-ChildItem $OutFolder -Filter *.zip | Where-Object { $_.Name -notin $beforeZips } | Select-Object -First 1
      if (-not $zip) { "[seed $seed] no bundle: $status"; continue }
      $x = Join-Path $OutFolder ("x-" + $zip.BaseName); [IO.Compression.ZipFile]::ExtractToDirectory($zip.FullName, $x)
      $img = [Drawing.Bitmap]::new((Join-Path $x 'screenshot.png'))
      try {
        $red = 0; $green = 0
        $data = $img.LockBits([Drawing.Rectangle]::new(0, 0, $img.Width, $img.Height), 'ReadOnly', [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $bytes = [byte[]]::new($data.Stride * $img.Height); [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length); $img.UnlockBits($data)
        for ($i = 0; $i -lt $bytes.Length; $i += 4) {
          $bb = $bytes[$i]; $gg = $bytes[$i + 1]; $rr = $bytes[$i + 2]
          if ($rr -ge 250 -and $gg -le 5 -and $bb -le 5) { $red++ } elseif ($gg -ge 250 -and $rr -le 5 -and $bb -le 5) { $green++ }  # the fixture's exact colours
        }
        $k = $rows | Where-Object kind -eq 'keep'
        "[seed $seed] $($img.Width)x$($img.Height); secret (red) pixels visible: $red; keep (green) pixels visible: $green of $([int]$k.w * [int]$k.h); files: $((Get-ChildItem $x).Name -join ', ') | $status"
      } finally { $img.Dispose() }
    } finally { Stop-Process -Id $fx.Id -ErrorAction SilentlyContinue }
  }
  $all = $win.FindAll($T::Descendants, [Windows.Automation.Condition]::TrueCondition)
  "unnamed buttons/edits/combos: " + ((@($all | Where-Object { $_.Current.ControlType.ProgrammaticName -match 'Button|Edit|ComboBox' -and -not $_.Current.Name.Trim() }) | ForEach-Object { $_.Current.AutomationId }) -join ',')
} finally { Stop-Process -Id $app.Id -ErrorAction SilentlyContinue }
