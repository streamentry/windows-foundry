<#
Synthetic invoice fixtures for the UI drives. The content is invented and labeled, so the app can pre-fill each field.

New-SyntheticPdf writes a one-page text PDF with the layout of the test project's MiniPdf (standard Helvetica, WinAnsi,
11 pt, lines 18 pt apart from y = 790, text at x = 50). The app renders it and reads it with Windows OCR.

New-SyntheticScan writes a 150 dpi US Letter page (1275 x 1650 px) as a PNG of black text on white, the way a scanner
saves a page. The app reads it with Windows OCR at full size and at 70 %.

Get-SyntheticInvoiceLines returns the five labeled fields that the confirm form pre-fills (Supplier, Invoice ID, Date,
Currency, Total). Nothing here is a real company, person or account.
#>

function Get-SyntheticInvoiceLines {
  param([Parameter(Mandatory)][int]$Number)
  $total = (100 + 17 * $Number).ToString('0.00', [Globalization.CultureInfo]::InvariantCulture)
  $day = (10 + $Number).ToString('00', [Globalization.CultureInfo]::InvariantCulture)
  return @(
    "Supplier: Offline Check Document $Number",
    "Invoice ID: OCR-$Number",
    "Date: 2026-11-$day",
    "Currency: EUR",
    "Total: $total"
  )
}

function Get-SyntheticInvoiceTotal {
  param([Parameter(Mandatory)][int]$Number)
  (100 + 17 * $Number).ToString('0.00', [Globalization.CultureInfo]::InvariantCulture)
}

function New-SyntheticPdf {
  param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string[]]$Lines)
  $ascii = [Text.Encoding]::ASCII
  $page = [Text.StringBuilder]::new()
  $y = 790
  foreach ($line in $Lines) {
    $text = $line.Replace('\', '\\').Replace('(', '\(').Replace(')', '\)')
    [void]$page.Append("BT /F1 11 Tf 50 $y Td ($text) Tj ET`n")
    $y -= 18
  }
  $stream = $ascii.GetBytes($page.ToString())
  $objects = @(
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>',
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>'
  )
  $ms = [IO.MemoryStream]::new()
  $offsets = [Collections.Generic.List[long]]::new()
  function Write-Ascii([string]$Text) {
    $bytes = $ascii.GetBytes($Text)
    $ms.Write($bytes, 0, $bytes.Length)
  }
  try {
    Write-Ascii "%PDF-1.4`n"
    for ($i = 0; $i -lt $objects.Count; $i++) {
      $offsets.Add($ms.Position)
      Write-Ascii ("{0} 0 obj`n{1}`nendobj`n" -f ($i + 1), $objects[$i])
    }
    $offsets.Add($ms.Position)
    Write-Ascii "5 0 obj`n<< /Length $($stream.Length) >>`nstream`n"
    $ms.Write($stream, 0, $stream.Length)
    Write-Ascii "`nendstream`nendobj`n"
    $xref = $ms.Position
    Write-Ascii "xref`n0 6`n0000000000 65535 f `n"
    foreach ($offset in $offsets) { Write-Ascii ("{0:D10} 00000 n `n" -f $offset) }
    Write-Ascii "trailer`n<< /Size 6 /Root 1 0 R >>`nstartxref`n$xref`n%%EOF`n"
    [IO.File]::WriteAllBytes($Path, $ms.ToArray())
  } finally {
    $ms.Dispose()
  }
}

function New-SyntheticScan {
  param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string[]]$Lines)
  Add-Type -AssemblyName System.Drawing
  $bitmap = [Drawing.Bitmap]::new(1275, 1650)
  $bitmap.SetResolution(150, 150)
  $graphics = [Drawing.Graphics]::FromImage($bitmap)
  $font = [Drawing.Font]::new('Arial', 16, [Drawing.FontStyle]::Regular, [Drawing.GraphicsUnit]::Point)
  try {
    $graphics.Clear([Drawing.Color]::White)
    $graphics.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $y = 150.0
    foreach ($line in $Lines) {
      $graphics.DrawString($line, $font, [Drawing.Brushes]::Black, [single]150, [single]$y)
      $y += 48
    }
    $bitmap.Save($Path, [Drawing.Imaging.ImageFormat]::Png)
  } finally {
    $font.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
  }
}

Export-ModuleMember -Function Get-SyntheticInvoiceLines, Get-SyntheticInvoiceTotal, New-SyntheticPdf, New-SyntheticScan
