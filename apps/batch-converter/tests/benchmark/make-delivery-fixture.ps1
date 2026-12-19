param([Parameter(Mandatory)][string]$Root, [int]$Seed = 7, [switch]$Large)
# Synthetic, labelled delivery fixture: 200 files named *.jpg (or 12 large photos with -Large). Refuses to touch an existing folder.
# truth.tsv: file, kind, displayed width, displayed height (after EXIF orientation).
if (Test-Path -LiteralPath $Root) { throw "Fixture root already exists: $Root" }
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory $Root | Out-Null
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$rng = [Random]::new($Seed)
$truth = [Collections.Generic.List[string]]::new(); $truth.Add("file`tkind`twidth`theight")
$n = 0
if ($Large) { $truth = $null }
function Save([Drawing.Bitmap]$bmp, [string]$name, [int]$q = 92) {
  $p = [Drawing.Imaging.EncoderParameters]::new(1); $p.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::Quality, [long]$q)
  $bmp.Save((Join-Path $Root $name), $jpeg, $p)
}
function Scene([int]$w, [int]$h) {
  $bmp = [Drawing.Bitmap]::new($w, $h); $g = [Drawing.Graphics]::FromImage($bmp)
  $g.Clear([Drawing.Color]::FromArgb(40 + $rng.Next(150), 80 + $rng.Next(120), 120 + $rng.Next(120)))
  for ($i = 0; $i -lt 25; $i++) {
    $b = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb($rng.Next(256), $rng.Next(256), $rng.Next(256)))
    $g.FillEllipse($b, $rng.Next($w), $rng.Next($h), $rng.Next(20, [Math]::Max(21, $w / 3)), $rng.Next(20, [Math]::Max(21, $h / 3))); $b.Dispose()
  }
  $g.Dispose(); return $bmp
}
function Name() { $script:n++; return ('IMG_{0:D4}.jpg' -f $script:n) }

if ($Large) {
  $t = [Collections.Generic.List[string]]::new(); $t.Add("file`tkind`twidth`theight")
  foreach ($o in 1, 1, 1, 1, 1, 1, 3, 6, 8, 3, 6, 8) {
    $dw = $rng.Next(6400, 8200); $dh = [int]($dw * 0.75)
    $disp = Scene $dw $dh; $g = [Drawing.Graphics]::FromImage($disp); $g.FillRectangle([Drawing.Brushes]::Red, 0, 0, [int]($dw / 5), [int]($dh / 5)); $g.Dispose()
    if ($o -ne 1) {
      switch ($o) { 3 { $disp.RotateFlip('Rotate180FlipNone') } 6 { $disp.RotateFlip('Rotate270FlipNone') } 8 { $disp.RotateFlip('Rotate90FlipNone') } }
      $prop = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([Drawing.Imaging.PropertyItem])
      $prop.Id = 0x0112; $prop.Type = 3; $prop.Len = 2; $prop.Value = [BitConverter]::GetBytes([uint16]$o); $disp.SetPropertyItem($prop)
    }
    $f = Name; Save $disp $f 70; $disp.Dispose(); $t.Add("$f`t$(if ($o -eq 1) { 'large' } else { "exif$o-large" })`t$dw`t$dh")
  }
  $t | Set-Content -Encoding utf8 (Join-Path (Split-Path $Root) ((Split-Path $Root -Leaf) + '-truth.tsv')); "files=$((Get-ChildItem $Root -File).Count)"; return
}
# 70 ordinary photos, 800..5000 px on the long side
for ($i = 0; $i -lt 70; $i++) {
  $long = $rng.Next(800, 5000); $short = [int]($long * (0.5 + $rng.NextDouble() * 0.5))
  $w, $h = if ($rng.Next(2)) { $long, $short } else { $short, $long }
  $b = Scene $w $h; $f = Name; Save $b $f; $b.Dispose(); $truth.Add("$f`tphoto`t$w`t$h")
}
# 30 EXIF-rotated: stored landscape; displayed with a red block at the top-left corner
foreach ($o in @(3, 6, 8) * 10) {
  $dw = $rng.Next(1200, 3200); $dh = [int]($dw * 0.75)
  $disp = Scene $dw $dh; $g = [Drawing.Graphics]::FromImage($disp); $g.FillRectangle([Drawing.Brushes]::Red, 0, 0, [int]($dw / 5), [int]($dh / 5)); $g.Dispose()
  # Store pixels so that applying orientation $o yields the displayed image.
  switch ($o) { 3 { $disp.RotateFlip('Rotate180FlipNone') } 6 { $disp.RotateFlip('Rotate270FlipNone') } 8 { $disp.RotateFlip('Rotate90FlipNone') } }
  $prop = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([Drawing.Imaging.PropertyItem])
  $prop.Id = 0x0112; $prop.Type = 3; $prop.Len = 2; $prop.Value = [BitConverter]::GetBytes([uint16]$o)
  $disp.SetPropertyItem($prop)
  $f = Name; Save $disp $f; $disp.Dispose(); $truth.Add("$f`texif$o`t$dw`t$dh")
}
# 30 high-entropy noise images, 1200..2400 px
for ($i = 0; $i -lt 30; $i++) {
  $w = $rng.Next(1200, 2400); $h = [int]($w * 0.75)
  $b = [Drawing.Bitmap]::new($w, $h, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
  $rect = [Drawing.Rectangle]::new(0, 0, $w, $h); $data = $b.LockBits($rect, 'WriteOnly', $b.PixelFormat)
  $bytes = [byte[]]::new($data.Stride * $h); $rng.NextBytes($bytes)
  [Runtime.InteropServices.Marshal]::Copy($bytes, 0, $data.Scan0, $bytes.Length); $b.UnlockBits($data)
  $f = Name; Save $b $f 95; $b.Dispose(); $truth.Add("$f`tnoise`t$w`t$h")
}
# 20 small images already inside the limits (must not be upscaled)
for ($i = 0; $i -lt 20; $i++) { $w = $rng.Next(200, 900); $h = $rng.Next(200, 900); $b = Scene $w $h; $f = Name; Save $b $f 85; $b.Dispose(); $truth.Add("$f`tsmall`t$w`t$h") }
# 20 opaque PNG files named .jpg (must never be written as PNG bytes under a .jpg name)
for ($i = 0; $i -lt 20; $i++) { $b = Scene 1000 800; $f = Name; $b.Save((Join-Path $Root $f), [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); $truth.Add("$f`tpng-named-jpg`t1000`t800") }
# 15 truncated JPEGs (damaged: must be reported, never passed)
for ($i = 0; $i -lt 15; $i++) {
  $b = Scene 1600 1200; $f = Name; Save $b $f; $b.Dispose()
  $all = [IO.File]::ReadAllBytes((Join-Path $Root $f)); [IO.File]::WriteAllBytes((Join-Path $Root $f), $all[0..([int]($all.Length * 0.4))]); $truth.Add("$f`ttruncated`t1600`t1200")
}
# 15 photos of 31 MP (over the 30 MP limit of the earlier build; this app accepts up to 60 MP)
for ($i = 0; $i -lt 15; $i++) { $b = Scene 6400 4900; $f = Name; Save $b $f 70; $b.Dispose(); $truth.Add("$f`toversize`t6400`t4900") }
$truth | Set-Content -Encoding utf8 (Join-Path (Split-Path $Root) ((Split-Path $Root -Leaf) + '-truth.tsv'))
"files=$((Get-ChildItem $Root -File).Count)"
