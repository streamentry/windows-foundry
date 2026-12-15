param([Parameter(Mandatory)][string]$Root, [int]$Seed = 7)
# Synthetic, labelled import-vs-archive fixture for edited copies. Refuses to touch an existing folder.
# Labels (truth.tsv): exact, resaved, resized, brighter, cropped = a copy of the archive photo named in column 3;
# burst = a different shot of the same scene (distinct original, must not be called a copy); new = unrelated.
if (Test-Path -LiteralPath $Root) { throw "Fixture root already exists: $Root" }
Add-Type -AssemblyName System.Drawing
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$pick = [Random]::new($Seed)

function Draw-Scene([int]$scene, [int]$moved) {
  $rng = [Random]::new($scene)
  $bmp = [Drawing.Bitmap]::new(640, 480)
  $g = [Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = 'AntiAlias'
  $g.Clear([Drawing.Color]::FromArgb($rng.Next(256), $rng.Next(256), $rng.Next(256)))
  $shift = [Random]::new($scene * 7919 + $moved)
  for ($i = 0; $i -lt 40; $i++) {
    $c = [Drawing.Color]::FromArgb($rng.Next(256), $rng.Next(256), $rng.Next(256))
    $x = $rng.Next(-60, 640); $y = $rng.Next(-60, 480); $w = $rng.Next(30, 220); $h = $rng.Next(30, 220)
    # A burst shot: the same scene, with a few shapes moved as if the subject moved between frames.
    if ($moved -gt 0 -and $i % 10 -eq $moved % 10) { $x += $shift.Next(-90, 90); $y += $shift.Next(-70, 70) }
    $b = [Drawing.SolidBrush]::new($c); $g.FillEllipse($b, $x, $y, $w, $h); $b.Dispose()
  }
  $g.Dispose(); return $bmp
}
function Save-Jpeg($bmp, [string]$path, [int]$quality = 92) {
  New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
  $p = [Drawing.Imaging.EncoderParameters]::new(1)
  $p.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::Quality, [long]$quality)
  $bmp.Save($path, $jpeg, $p)
}
function Edit-Image($src, [string]$kind) {
  switch ($kind) {
    'resized' { $out = [Drawing.Bitmap]::new(320, 240); $g = [Drawing.Graphics]::FromImage($out); $g.InterpolationMode = 'HighQualityBicubic'; $g.DrawImage($src, 0, 0, 320, 240); $g.Dispose(); return $out }
    'cropped' { $out = [Drawing.Bitmap]::new(576, 432); $g = [Drawing.Graphics]::FromImage($out); $g.DrawImage($src, [Drawing.Rectangle]::new(0, 0, 576, 432), [Drawing.Rectangle]::new(32, 24, 576, 432), 'Pixel'); $g.Dispose(); return $out }
    'brighter' {
      $out = [Drawing.Bitmap]::new(640, 480); $g = [Drawing.Graphics]::FromImage($out)
      $m = [Drawing.Imaging.ColorMatrix]::new(); $m.Matrix40 = 0.08; $m.Matrix41 = 0.08; $m.Matrix42 = 0.08
      $a = [Drawing.Imaging.ImageAttributes]::new(); $a.SetColorMatrix($m)
      $g.DrawImage($src, [Drawing.Rectangle]::new(0, 0, 640, 480), 0, 0, 640, 480, 'Pixel', $a); $g.Dispose(); return $out
    }
    default { return $src }
  }
}

$archive = Join-Path $Root 'Archive'; $incoming = Join-Path $Root 'PhoneImport'
$names = @{}
for ($n = 1; $n -le 200; $n++) {
  $year = 2022 + [int][Math]::Floor(($n - 1) / 70); $month = '{0:D2}' -f ((($n - 1) % 12) + 1)
  $rel = "$year\$year-$month\Photo $n.jpg"; $names[$n] = $rel
  $bmp = Draw-Scene ($Seed * 1000 + $n) 0; Save-Jpeg $bmp (Join-Path $archive $rel); $bmp.Dispose()
}
$truth = [Collections.Generic.List[string]]::new(); $truth.Add("incoming`tlabel`tarchive")
$order = 1..200 | Sort-Object { $pick.Next() }
$k = 0; $img = 1
function Next-Scene { $script:k++; return $order[$script:k - 1] }
foreach ($kind in 'exact', 'resaved', 'resized', 'brighter', 'cropped') {
  for ($i = 0; $i -lt 10; $i++) {
    $n = Next-Scene; $dst = Join-Path $incoming ('IMG_{0:D4}.jpg' -f $img++)
    New-Item -ItemType Directory -Force $incoming | Out-Null
    if ($kind -eq 'exact') { Copy-Item (Join-Path $archive $names[$n]) $dst }
    else {
      $src = [Drawing.Bitmap]::new((Join-Path $archive $names[$n]))
      $out = Edit-Image $src $kind
      Save-Jpeg $out $dst ($(if ($kind -eq 'resaved') { 60 } else { 88 }))
      if (-not [object]::ReferenceEquals($out, $src)) { $out.Dispose() }; $src.Dispose()
    }
    $truth.Add("$(Split-Path $dst -Leaf)`t$kind`t$($names[$n])")
  }
}
for ($i = 0; $i -lt 15; $i++) {
  $n = Next-Scene; $dst = Join-Path $incoming ('IMG_{0:D4}.jpg' -f $img++)
  $bmp = Draw-Scene ($Seed * 1000 + $n) (1 + $i); Save-Jpeg $bmp $dst; $bmp.Dispose()
  $truth.Add("$(Split-Path $dst -Leaf)`tburst`t$($names[$n])")
}
for ($i = 0; $i -lt 15; $i++) {
  $dst = Join-Path $incoming ('IMG_{0:D4}.jpg' -f $img++)
  $bmp = Draw-Scene ($Seed * 1000 + 5000 + $i) 0; Save-Jpeg $bmp $dst; $bmp.Dispose()
  $truth.Add("$(Split-Path $dst -Leaf)`tnew`t")
}
$truth | Set-Content -Encoding utf8 (Join-Path $Root 'truth.tsv')
"archive=$((Get-ChildItem $archive -Recurse -File).Count) incoming=$((Get-ChildItem $incoming -File).Count)"
