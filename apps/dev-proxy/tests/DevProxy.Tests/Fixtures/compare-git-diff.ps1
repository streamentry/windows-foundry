param([string]$Data, [string]$Git = 'C:\Program Files\Git\cmd\git.exe')
# Same 100 pairs, the way a snapshot or diff review works: any textual difference is a flag.
# Raw files, and with keys sorted (as a snapshot test that normalizes key order would see them).
$labels = Import-Csv (Join-Path $Data 'pairs\labels.tsv') -Delimiter "`t" -Header id, material, kind
$norm = Join-Path $Data 'sorted'; New-Item -ItemType Directory -Force $norm | Out-Null
$py = "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe"
& $py -I -c "import json,sys,glob,os; [open(os.path.join(sys.argv[2],os.path.basename(f)),'w').write(json.dumps(json.load(open(f)),indent=2,sort_keys=True)) for f in glob.glob(os.path.join(sys.argv[1],'*.json'))]" (Join-Path $Data 'pairs') $norm
foreach ($mode in 'raw', 'sorted keys') {
  $dir = if ($mode -eq 'raw') { Join-Path $Data 'pairs' } else { $norm }
  $tp = 0; $fp = 0; $lines = 0; $w = [Diagnostics.Stopwatch]::StartNew()
  foreach ($l in $labels) {
    $d = & $Git diff --no-index --unified=0 (Join-Path $dir "$($l.id)-before.json") (Join-Path $dir "$($l.id)-after.json")
    $flag = $LASTEXITCODE -ne 0; $lines += @($d | Where-Object { $_ -match '^[+-][^+-]' }).Count
    if ($flag -and $l.material -eq '1') { $tp++ } elseif ($flag) { $fp++ }
  }
  "git diff ($mode): material flagged $tp/50, non-material flagged $fp/50, $lines changed lines to read, $([math]::Round($w.Elapsed.TotalSeconds,1)) s"
}
$secrets = 0; foreach ($l in $labels) { if ((Get-Content -Raw (Join-Path $Data "pairs\$($l.id)-before.json")) -match '"access_token": "tok-') { $secrets++ } }
"raw baselines that a snapshot would store with a live-looking access token: $secrets/100"
