param([string]$In, [string]$OutDir, [string]$Truth, [int]$MaxW = 1600, [int]$MaxH = 1600, [int]$MaxKB = 300, [string]$Label = 'tool')
# Checks every file a tool wrote, using the same rules as drive-and-verify.ps1. A written file counts as "delivered".
Add-Type -AssemblyName System.Drawing
$rows = Import-Csv $Truth -Delimiter "`t"
$res = foreach ($t in $rows) {
  $o = Join-Path $OutDir $t.file
  $problems = @()
  $written = Test-Path $o
  if ($written) {
    $len = (Get-Item $o).Length
    $bytes = [IO.File]::ReadAllBytes($o)
    $isJpeg = $bytes.Length -gt 3 -and $bytes[0] -eq 0xFF -and $bytes[1] -eq 0xD8
    if (-not $isJpeg) { $problems += 'not a JPEG' }
    try {
      $img = [Drawing.Bitmap]::new($o)
      try {
        $orient = if ($img.PropertyIdList -contains 0x0112) { [BitConverter]::ToUInt16($img.GetPropertyItem(0x0112).Value, 0) } else { 1 }
        # displayed size = what a viewer shows after applying the orientation tag
        $dw, $dh = if ($orient -in 5, 6, 7, 8) { $img.Height, $img.Width } else { $img.Width, $img.Height }
        if ($dw -gt $MaxW -or $dh -gt $MaxH) { $problems += "dimensions ${dw}x$dh exceed contract" }
        if ($len -gt $MaxKB * 1000) { $problems += "size $len exceeds contract" }
        $tw = [double]::Parse($t.width); $th = [double]::Parse($t.height)
        if ($dw -gt $tw -or $dh -gt $th) { $problems += 'upscaled' }
        $ratio = [math]::Min(1.0, [math]::Min($MaxW / $tw, $MaxH / $th))
        if ([math]::Abs($tw * $ratio - $dw) -ge 1.5 -or [math]::Abs($th * $ratio - $dh) -ge 1.5) { $problems += "aspect/size ${dw}x$dh from $($t.width)x$($t.height)" }
        if ($t.kind -like 'exif*') {
          # Upright as displayed: apply the tag, then look for the red block top-left.
          switch ($orient) { 3 { $img.RotateFlip('Rotate180FlipNone') } 6 { $img.RotateFlip('Rotate90FlipNone') } 8 { $img.RotateFlip('Rotate270FlipNone') } }
          $px = $img.GetPixel([int]($img.Width / 20), [int]($img.Height / 20))
          if (-not ($px.R -gt 180 -and $px.G -lt 90 -and $px.B -lt 90)) { $problems += 'not upright' }
        }
        if ($t.kind -eq 'truncated') { $problems += 'damaged source delivered' }
      } finally { $img.Dispose() }
    } catch { $problems += 'unreadable output' }
  }
  [pscustomobject]@{ File = $t.file; Kind = $t.kind; Written = $written; Problems = ($problems -join '; ') }
}
"== $Label"
$res | Group-Object Kind | ForEach-Object {
  '{0,-14} n={1,3}  delivered={2,3}  delivered but wrong={3}' -f $_.Name, $_.Count, @($_.Group | ? Written).Count, @($_.Group | ? Problems).Count
}
$feasible = @($res | ? { $_.Kind -in 'photo', 'exif3', 'exif6', 'exif8', 'small' })
"feasible delivered correctly: $(@($feasible | ? { $_.Written -and -not $_.Problems }).Count) / $($feasible.Count)"
"delivered but wrong (all kinds): $(@($res | ? Problems).Count)"
$res | ? Problems | Group-Object Kind, { $_.Problems -replace '\d+', '#' } | Select-Object -First 8 | % { "  $($_.Count)  $($_.Name)" }
