param([string]$Data, [string]$WinMerge = "$env:LOCALAPPDATA\Programs\WinMerge\WinMergeU.exe")
# The same 100 cases through WinMerge with its most forgiving text options (ignore whitespace, blank lines, case and
# line endings). A case is flagged when the report has any difference block; differing lines are what a reviewer reads.
$labels = Import-Csv (Join-Path $Data 'labels.tsv') -Delimiter "`t" -Header id, material, kind, title, noise
$out = Join-Path $Data 'winmerge-reports'; New-Item -ItemType Directory -Force $out | Out-Null
$tp = 0; $fp = 0; $lines = 0; $blocks = 0; $byNoise = @{}; $w = [Diagnostics.Stopwatch]::StartNew()
foreach ($l in $labels) {
  $rep = Join-Path $out "$($l.id).html"
  $p = Start-Process $WinMerge -ArgumentList "/noninteractive /minimize /u /ignorews /ignoreblanklines /ignorecase /ignoreeol /or `"$rep`" `"$(Join-Path $Data "$($l.id)-old.txt")`" `"$(Join-Path $Data "$($l.id)-new.txt")`"" -PassThru
  if (-not $p.WaitForExit(60000)) { Stop-Process $p; throw "WinMerge timed out on $($l.id)" }
  $ids = [regex]::Matches([IO.File]::ReadAllText($rep), 'id="d(\d+)_(\d+)"')
  $flag = $ids.Count -gt 0; $lines += $ids.Count; $blocks += @($ids | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique).Count
  if ($l.material -eq '1' -and $flag) { $tp++ } elseif ($flag) { $fp++; $byNoise[$l.noise] = 1 + $byNoise[$l.noise] }
}
$v = (Get-Item $WinMerge).VersionInfo.ProductVersion
"WinMerge $v (ignore whitespace/blank lines/case/EOL): material flagged $tp/50, false alarms $fp/50 ($((($byNoise.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Value)" }) -join ', '))), $blocks difference blocks and $lines differing lines to read, $([math]::Round($w.Elapsed.TotalSeconds,1)) s"
