param([string]$Data, [string]$Git = 'C:\Program Files\Git\cmd\git.exe')
# The same 100 cases through line and word diff tools: git diff (several modes) and Windows fc /W.
# A tool "flags" a case when it reports any difference; the lines it prints are what a reviewer must read.
$labels = Import-Csv (Join-Path $Data 'labels.tsv') -Delimiter "`t" -Header id, material, kind, title, noise
$modes = [ordered]@{ 'git diff' = @(); 'git diff -w' = @('-w'); 'git diff --word-diff' = @('--word-diff'); 'git diff --word-diff -w' = @('--word-diff', '-w') }
foreach ($m in $modes.Keys) {
  $tp = 0; $fp = 0; $lines = 0; $byNoise = @{}; $w = [Diagnostics.Stopwatch]::StartNew()
  foreach ($l in $labels) {
    $d = @(& $Git diff --no-index @($modes[$m]) (Join-Path $Data "$($l.id)-old.txt") (Join-Path $Data "$($l.id)-new.txt"))
    $body = @($d | Where-Object { $_ -notmatch '^(diff |index |--- |\+\+\+ |@@)' -and ($_ -match '^[+-]' -or $_ -match '\[-|\{\+') })
    $flag = $body.Count -gt 0; $lines += $body.Count
    if ($l.material -eq '1' -and $flag) { $tp++ } elseif ($flag) { $fp++; $byNoise[$l.noise] = 1 + $byNoise[$l.noise] }
  }
  "${m}: material flagged $tp/50, false alarms $fp/50 ($((($byNoise.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Value)" }) -join ', '))), $lines changed lines to read, $([math]::Round($w.Elapsed.TotalSeconds,1)) s"
}
$tp = 0; $fp = 0; $lines = 0; $byNoise = @{}
foreach ($l in $labels) {
  $d = @(fc.exe /W /N (Join-Path $Data "$($l.id)-old.txt") (Join-Path $Data "$($l.id)-new.txt")); $flag = $LASTEXITCODE -eq 1
  $lines += @($d | Where-Object { $_ -match '^\s+\d+:' }).Count
  if ($l.material -eq '1' -and $flag) { $tp++ } elseif ($flag) { $fp++; $byNoise[$l.noise] = 1 + $byNoise[$l.noise] }
}
"fc /W: material flagged $tp/50, false alarms $fp/50 ($((($byNoise.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name) $($_.Value)" }) -join ', '))), $lines lines to read"
