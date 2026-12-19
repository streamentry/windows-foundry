param([string]$Exe, [string]$In, [string]$OutParent, [string]$Truth, [int]$MaxW = 1600, [int]$MaxH = 1600, [int]$MaxKB = 300, [switch]$AllowReduction)
# Drives the real app through UI Automation (run from an MTA PowerShell: powershell -MTA), then checks every PASS output with GDI+.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
# Set DOTNET_ROOT beforehand if the app needs a user-local .NET runtime.
$U = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.TreeScope]
function ById($id) { for ($i = 0; $i -lt 25; $i++) { $e = $win.FindFirst($T::Descendants, [Windows.Automation.PropertyCondition]::new($U::AutomationIdProperty, $id)); if ($e) { return $e }; Start-Sleep -Milliseconds 200 }; throw "no $id" }
function Set-Val($id, $v) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($v) }
function Get-Val($id) { (ById $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value }

$before = @{}; Get-ChildItem $In -File | ForEach-Object { $before[$_.Name] = (Get-FileHash $_.FullName).Hash }
New-Item -ItemType Directory -Force $OutParent | Out-Null
$p = Start-Process $Exe -PassThru
try {
  $win = $null; for ($i = 0; $i -lt 60 -and -not $win; $i++) { Start-Sleep -Milliseconds 300; $win = $U::RootElement.FindFirst($T::Children, [Windows.Automation.PropertyCondition]::new($U::ProcessIdProperty, $p.Id)) }
  Set-Val 'Source' $In; Set-Val 'Destination' $OutParent; Set-Val 'Width' "$MaxW"; Set-Val 'Height' "$MaxH"; Set-Val 'Kilobytes' "$MaxKB"
  $sw = [Diagnostics.Stopwatch]::StartNew()
  (ById 'Run').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
  for ($i = 0; $i -lt 3000; $i++) { Start-Sleep -Milliseconds 200; if ($i -gt 2 -and (ById 'Run').Current.IsEnabled -and (ById 'Status').Current.Name -notmatch '^(Preparing|Converting)') { break } }
  $sw.Stop()
  "status: $((ById 'Status').Current.Name)  [$([math]::Round($sw.Elapsed.TotalSeconds,1)) s]"
  $report = (Get-Val 'Output') -split "`r`n|`r|`n"
  $all = $win.FindAll($T::Descendants, [Windows.Automation.Condition]::TrueCondition)
  "unnamed buttons/edits: " + ((@($all | ? { $_.Current.ControlType.ProgrammaticName -match 'Button|Edit' -and -not $_.Current.Name.Trim() }) | % { $_.Current.AutomationId }) -join ',')
} finally { Stop-Process -Id $p.Id -ErrorAction SilentlyContinue }

$outDir = ($report | Where-Object { $_ -like 'Output: *' } | Select-Object -First 1) -replace '^Output: ', ''
$truthRows = @{}; Import-Csv $Truth -Delimiter "`t" | ForEach-Object { $truthRows[$_.file] = $_ }
$rows = foreach ($line in $report | Where-Object { $_ -match '^IMG_\d+\.jpg \| ' }) {
  $file, $outcome = $line -split ' \| ', 2
  $t = $truthRows[$file]; $pass = $outcome -like 'PASS*'
  $problems = @(); $reduced = $false
  if ($pass) {
    $o = Join-Path $outDir $file
    if (-not (Test-Path $o)) { $problems += 'marked PASS but no file' }
    else {
      $len = (Get-Item $o).Length
      $img = [Drawing.Bitmap]::new($o)
      try {
        if ($img.PropertyIdList -contains 0x0112) { $problems += 'output still carries an EXIF orientation tag' }
        if ($img.Width -gt $MaxW -or $img.Height -gt $MaxH) { $problems += "dimensions $($img.Width)x$($img.Height) exceed contract" }
        if ($len -gt $MaxKB * 1000) { $problems += "size $len bytes exceeds contract" }
        if ($img.Width -gt [int]$t.width -or $img.Height -gt [int]$t.height) { $problems += 'upscaled' }
        # Fitted size of the displayed original within 1 px rounding. With -AllowReduction (the app shrinks content further
        # when the byte limit cannot be met at its quality floor, and says so) a smaller size counts if the aspect ratio holds.
        $tw = [double]::Parse($t.width); $th = [double]::Parse($t.height)
        $ratio = [math]::Min(1.0, [math]::Min($MaxW / $tw, $MaxH / $th))
        if ($AllowReduction -and $img.Width -lt [math]::Floor($tw * $ratio)) { $ratio = $img.Width / $tw; $reduced = $true } else { $reduced = $false }
        if ([math]::Abs($tw * $ratio - $img.Width) -ge 1 -or [math]::Abs($th * $ratio - $img.Height) -ge 1) { $problems += "aspect changed: $($img.Width)x$($img.Height) from $($t.width)x$($t.height)" }
        if ($t.kind -like 'exif*') {
          $px = $img.GetPixel([int]($img.Width / 20), [int]($img.Height / 20))
          if (-not ($px.R -gt 180 -and $px.G -lt 90 -and $px.B -lt 90)) { $problems += "not upright (top-left pixel $($px.R),$($px.G),$($px.B))" }
        }
      } finally { $img.Dispose() }
    }
  }
  [pscustomobject]@{ File = $file; Kind = $t.kind; Pass = $pass; Reduced = ($pass -and $reduced); Outcome = $outcome; Problems = ($problems -join '; ') }
}
$changed = @(Get-ChildItem $In -File | Where-Object { $before[$_.Name] -ne (Get-FileHash $_.FullName).Hash }).Count
$extra = @(Get-ChildItem $outDir -File | Where-Object { $n = $_.Name; $n -notin 'delivery-manifest.csv', 'delivery-contract.json' -and -not ($rows | Where-Object { $_.File -eq $n -and $_.Pass }) }).Count
"reported rows: $(@($rows).Count) of $($truthRows.Count); originals changed: $changed; output files not marked PASS: $extra"
$rows | Group-Object Kind | ForEach-Object {
  $passN = @($_.Group | Where-Object Pass).Count; $bad = @($_.Group | Where-Object Problems).Count
  '{0,-14} n={1,3}  PASS={2,3}  PASS but wrong={3}  reduced to fit={4}' -f $_.Name, $_.Count, $passN, $bad, @($_.Group | Where-Object Reduced).Count
}
"--- problems"; $rows | Where-Object Problems | Select-Object -First 10 | ForEach-Object { "$($_.File) ($($_.Kind)): $($_.Problems)" }
"--- non-pass outcomes"; $rows | Where-Object { -not $_.Pass } | Group-Object Kind, { ($_.Outcome -replace '\d[\d,]*', '#') } | ForEach-Object { "$($_.Count)  $($_.Name)" }
