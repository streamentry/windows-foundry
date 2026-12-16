param([string]$NConvert, [string]$In, [string]$Out, [ValidateSet('preset', 'loop')][string]$Mode, [int]$MaxBytes = 300000)
# NConvert with a reasonable marketplace setup (it has no rotate-by-EXIF option that works with resizing; -jpegtrans exif skips the resize): shrink only, longest side 1600, JPEG out.
# preset: one batch call at quality 85. loop: per file, quality 95 down to 25 until the file is <= MaxBytes;
# if no quality fits, the output is deleted (what a careful script would do).
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$common = @('-quiet', '-overwrite', '-out', 'jpeg', '-ratio', '-rtype', 'lanczos', '-rflag', 'decr', '-resize', 'longest', '1600')
$files = Get-ChildItem $In -File -Filter *.jpg | Sort-Object Name
$errors = 0
if ($Mode -eq 'preset') {
  & $NConvert @common -q 85 -o (Join-Path $Out '%') @($files.FullName) 2>&1 | Out-Null
  if ($LASTEXITCODE -ne 0) { $errors++ }
} else {
  foreach ($f in $files) {
    $target = Join-Path $Out $f.Name; $fits = $false
    foreach ($q in 95, 90, 85, 80, 75, 70, 65, 60, 55, 50, 45, 40, 35, 30, 25) {
      & $NConvert @common -q $q -o $target $f.FullName 2>&1 | Out-Null
      if ($LASTEXITCODE -ne 0) { $errors++; break }
      if ((Test-Path $target) -and (Get-Item $target).Length -le $MaxBytes) { $fits = $true; break }
    }
    if (-not $fits -and (Test-Path $target)) { Remove-Item $target }
  }
}
"nconvert error exits: $errors"
