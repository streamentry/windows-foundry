param([Parameter(Mandatory)][string]$Root)
# Synthetic, labelled import-vs-archive fixture. Refuses to touch an existing folder.
if (Test-Path -LiteralPath $Root) { throw "Fixture root already exists: $Root" }
Add-Type -AssemblyName System.Drawing
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
function New-Photo([string]$path, [int]$seed, [int]$quality = 90) {
  $rng = [Random]::new($seed)
  $bmp = [Drawing.Bitmap]::new(320, 240)
  $g = [Drawing.Graphics]::FromImage($bmp)
  $g.Clear([Drawing.Color]::FromArgb($rng.Next(256), $rng.Next(256), $rng.Next(256)))
  for ($i = 0; $i -lt 60; $i++) {
    $b = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb($rng.Next(256), $rng.Next(256), $rng.Next(256)))
    $g.FillEllipse($b, $rng.Next(-40, 320), $rng.Next(-40, 240), $rng.Next(10, 120), $rng.Next(10, 120)); $b.Dispose()
  }
  for ($i = 0; $i -lt 4000; $i++) { $bmp.SetPixel($rng.Next(320), $rng.Next(240), [Drawing.Color]::FromArgb($rng.Next(256), $rng.Next(256), $rng.Next(256))) }
  $p = [Drawing.Imaging.EncoderParameters]::new(1)
  $p.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::Quality, [long]$quality)
  New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
  $bmp.Save($path, $jpeg, $p); $g.Dispose(); $bmp.Dispose()
}
$archive = Join-Path $Root 'Archive'; $incoming = Join-Path $Root 'PhoneImport'
$truth = [Collections.Generic.List[string]]::new()
# Archive: 300 photos nested by year/month, as a family archive usually is.
$archived = @()
for ($n = 1; $n -le 300; $n++) {
  $year = 2022 + [int][Math]::Floor(($n - 1) / 100); $month = '{0:D2}' -f ((($n - 1) % 12) + 1)
  $p = Join-Path $archive "$year\$year-$month\Photo $n.jpg"; New-Photo $p $n; $archived += $p
}
# Incoming: 70 exact copies under new camera names, 40 new photos, 10 re-saved edits of archived photos.
$k = 1
foreach ($n in (1..70 | ForEach-Object { $_ * 4 })) {
  $dst = Join-Path $incoming ('IMG_{0:D4}.jpg' -f $k++); New-Item -ItemType Directory -Force $incoming | Out-Null
  Copy-Item $archived[$n - 1] $dst; $truth.Add("$(Split-Path $dst -Leaf)`tin-archive")
}
for ($n = 1001; $n -le 1040; $n++) { $dst = Join-Path $incoming ('IMG_{0:D4}.jpg' -f $k++); New-Photo $dst $n; $truth.Add("$(Split-Path $dst -Leaf)`tmissing") }
for ($n = 2; $n -le 20; $n += 2) { $dst = Join-Path $incoming ('IMG_{0:D4}.jpg' -f $k++); New-Photo $dst $n 70; $truth.Add("$(Split-Path $dst -Leaf)`tedited-copy") }
$truth | Set-Content -Encoding utf8 (Join-Path $Root 'truth.tsv')
"archive=$((Get-ChildItem $archive -Recurse -File).Count) incoming=$((Get-ChildItem $incoming -File).Count)"
