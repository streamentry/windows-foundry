param([Parameter(Mandatory)][string]$Root, [int]$Files = 40, [int]$Seed = 7)
# Synthetic "scanned archive": image-only PDFs (no text layer), slight skew and speckle noise,
# with labelled ID lookups. Refuses to touch an existing folder.
if (Test-Path -LiteralPath $Root) { throw "Fixture root already exists: $Root" }
Add-Type -AssemblyName System.Drawing
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$rng = [Random]::new($Seed)
$words = 'the supplier shall deliver goods according to schedule payment terms net thirty days warranty period applies from acceptance date maintenance service includes parts labour and travel within region notice must be given in writing termination for convenience requires ninety days'.Split(' ')
$fonts = 'Arial', 'Times New Roman', 'Consolas', 'Calibri'

function New-Id([string]$kind) {
  $d = { param($n) -join (1..$n | ForEach-Object { $rng.Next(10) }) }
  $a = { param($n) -join (1..$n | ForEach-Object { 'ABCDEFGHJKLMNPRSTUVWXYZ23456789'[$rng.Next(31)] }) }
  switch ($kind) {
    'inv' { "INV-2026-$(& $d 4)" }
    'sn' { "SN $(& $a 4)-$(& $a 4)" }
    'po' { "PO-$(& $d 6)" }
    'ct' { "CTR/$(& $d 2)/$(& $d 3)" }
  }
}
# A near-miss: same ID with one digit changed, planted elsewhere as a distractor.
function Near([string]$id) {
  $chars = $id.ToCharArray(); $idx = @(0..($chars.Length - 1) | Where-Object { [char]::IsDigit($chars[$_]) })
  if ($idx.Count -eq 0) { $i = $chars.Length - 1; $chars[$i] = if ($chars[$i] -eq 'Z') { 'Y' } else { [char]([int]$chars[$i] + 1) }; return -join $chars }
  $i = $idx[$rng.Next($idx.Count)]; $chars[$i] = [char](48 + ((([int]$chars[$i] - 48) + 1 + $rng.Next(8)) % 10)); -join $chars
}
# How a person might type the ID: as printed, lower case, or without separators.
function Typed([string]$id) {
  switch ($rng.Next(3)) { 0 { $id } 1 { $id.ToLowerInvariant() } 2 { ($id -replace '[\s\-/]', '') } }
}

function Write-Pdf([string]$path, [string[]]$jpegs) {
  $fs = [IO.File]::Create($path); $offsets = [Collections.Generic.List[long]]::new()
  $enc = [Text.Encoding]::ASCII
  function W([string]$s) { $b = $enc.GetBytes($s); $fs.Write($b, 0, $b.Length) }
  W "%PDF-1.4`n"
  $n = $jpegs.Count; $kids = (0..($n - 1) | ForEach-Object { "$(3 + 3 * $_) 0 R" }) -join ' '
  $offsets.Add($fs.Position); W "1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj`n"
  $offsets.Add($fs.Position); W "2 0 obj << /Type /Pages /Kids [$kids] /Count $n >> endobj`n"
  for ($p = 0; $p -lt $n; $p++) {
    $o = 3 + 3 * $p; $img = [IO.File]::ReadAllBytes($jpegs[$p]); $content = "q 612 0 0 792 0 0 cm /Im0 Do Q"
    $offsets.Add($fs.Position); W "$o 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /XObject << /Im0 $($o + 2) 0 R >> >> /Contents $($o + 1) 0 R >> endobj`n"
    $offsets.Add($fs.Position); W "$($o + 1) 0 obj << /Length $($content.Length) >> stream`n$content`nendstream endobj`n"
    $offsets.Add($fs.Position); W "$($o + 2) 0 obj << /Type /XObject /Subtype /Image /Width 1700 /Height 2200 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length $($img.Length) >> stream`n"
    $fs.Write($img, 0, $img.Length); W "`nendstream endobj`n"
  }
  $xref = $fs.Position; W "xref`n0 $($offsets.Count + 1)`n0000000000 65535 f `n"
  foreach ($off in $offsets) { W (("{0:D10} 00000 n " -f $off) + "`n") }
  W "trailer << /Size $($offsets.Count + 1) /Root 1 0 R >>`nstartxref`n$xref`n%%EOF`n"; $fs.Dispose()
}

function New-Page([string]$out, [string]$title, [hashtable]$plant) {
  $bmp = [Drawing.Bitmap]::new(1700, 2200); $g = [Drawing.Graphics]::FromImage($bmp)
  $g.Clear([Drawing.Color]::FromArgb(250, 249, 245)); $g.TextRenderingHint = 'AntiAlias'
  $g.TranslateTransform(850, 1100); $g.RotateTransform(($rng.NextDouble() - 0.5) * 1.6); $g.TranslateTransform(-850, -1100)
  $font = [Drawing.Font]::new($fonts[$rng.Next($fonts.Count)], [single](10 + $rng.Next(3)), [Drawing.FontStyle]::Regular, [Drawing.GraphicsUnit]::Point)
  $bold = [Drawing.Font]::new('Arial', [single]16, [Drawing.FontStyle]::Bold, [Drawing.GraphicsUnit]::Point)
  $ink = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(30, 30, 35))
  $g.DrawString($title, $bold, $ink, 160, 150)
  for ($line = 0; $line -lt 32; $line++) {
    $text = -join (1..(7 + $rng.Next(5)) | ForEach-Object { $words[$rng.Next($words.Count)] + ' ' })
    if ($plant.ContainsKey($line)) { $text = "$($plant[$line]) $text" }
    $g.DrawString($text.Trim(), $font, $ink, 160, 300 + $line * 56)
  }
  for ($i = 0; $i -lt 2500; $i++) { $v = $rng.Next(120, 220); $bmp.SetPixel($rng.Next(1700), $rng.Next(2200), [Drawing.Color]::FromArgb($v, $v, $v)) }
  $p = [Drawing.Imaging.EncoderParameters]::new(1); $p.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::Quality, [long]70)
  $bmp.Save($out, $jpeg, $p); $g.Dispose(); $bmp.Dispose()
}

$docs = Join-Path $Root 'Scans'; $tmp = Join-Path $Root 'pages.tmp'
New-Item -ItemType Directory $docs, $tmp | Out-Null
$tasks = [Collections.Generic.List[string]]::new(); $tasks.Add("query`tprinted`tfile`tpage")
$labels = @{ inv = 'Invoice reference'; sn = 'Serial number'; po = 'Purchase order'; ct = 'Contract' }
for ($f = 1; $f -le $Files; $f++) {
  $pages = 1 + $rng.Next(4); $jp = @(); $name = ('Scan {0:D3}.pdf' -f $f)
  for ($p = 1; $p -le $pages; $p++) {
    $plant = @{}; $slots = 0..31 | Sort-Object { $rng.Next() } | Select-Object -First 4
    $kind = @('inv', 'sn', 'po', 'ct')[$rng.Next(4)]; $id = New-Id $kind
    $plant[$slots[0]] = "$($labels[$kind]): $id"
    $tasks.Add("$(Typed $id)`t$id`t$name`t$p")
    $plant[$slots[1]] = "Ref $(Near $id)"            # distractor on the same page
    $plant[$slots[2]] = "$($labels[$kind]): $(Near $id)"
    $j = Join-Path $tmp "$f-$p.jpg"; New-Page $j "Archive document $f page $p" $plant; $jp += $j
  }
  Write-Pdf (Join-Path $docs $name) $jp
}
Remove-Item $tmp -Recurse
$tasks | Set-Content -Encoding utf8 (Join-Path $Root 'tasks.tsv')
"pdfs=$((Get-ChildItem $docs).Count) tasks=$($tasks.Count - 1)"
