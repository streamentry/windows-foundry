param([int]$Seed = 7, [string]$Truth = (Join-Path $PSScriptRoot 'truth.tsv'), [int]$DelayMs = 400)
# Synthetic 200-item clipboard workload. Every item carries a unique marker so the store can be audited:
#  100 normal snippets (no signal)                         -> keeping them is fine
#   40 secrets with ExcludeClipboardContentFromMonitorProcessing (password-manager style signal)
#   30 secrets with CanIncludeInClipboardHistory = 0 (Windows history opt-out signal)
#   30 secrets with no signal (look like API tokens)       -> only a capture-minimizing design avoids them
# Restores the previous clipboard text at the end.
Add-Type -AssemblyName System.Windows.Forms
$rng = [Random]::new($Seed)
$prev = try { [Windows.Forms.Clipboard]::GetText() } catch { '' }
$kinds = @(@('normal') * 100) + @(@('secret-exclude') * 40) + @(@('secret-nohistory') * 30) + @(@('secret-nosignal') * 30)
$kinds = $kinds | Sort-Object { $rng.Next() }
$rows = @('marker`tkind' -replace '`t', "`t")
$i = 0
foreach ($k in $kinds) {
  $i++; $m = 'WFQ{0:D4}X{1}' -f $i, $rng.Next(100000, 999999)
  $text = if ($k -eq 'normal') { "SELECT * FROM orders WHERE id = $i; -- $m" } else { "sk_live_FAKE$($rng.Next(10000000,99999999))$m" }
  $d = [Windows.Forms.DataObject]::new(); $d.SetText($text)
  if ($k -eq 'secret-exclude') { $d.SetData('ExcludeClipboardContentFromMonitorProcessing', [IO.MemoryStream]::new([byte[]](0,0,0,0))) }
  if ($k -eq 'secret-nohistory') { $d.SetData('CanIncludeInClipboardHistory', [IO.MemoryStream]::new([BitConverter]::GetBytes([int]0))) }
  for ($t = 0; $t -lt 5; $t++) { try { [Windows.Forms.Clipboard]::SetDataObject($d, $true); break } catch { Start-Sleep -Milliseconds 100 } }
  $rows += "$m`t$k"
  Start-Sleep -Milliseconds $DelayMs
}
$rows | Set-Content -Encoding utf8 $Truth
if ($prev) { [Windows.Forms.Clipboard]::SetText($prev) } else { [Windows.Forms.Clipboard]::Clear() }
"wrote $i items; previous clipboard text restored: $([bool]$prev)"
