param([string]$Root)
# Synthetic PC migration for Desktop Reset. Creates targets under an "old" layout, makes 110 .lnk shortcuts to them in
# <Root>\backup, then migrates the files the way a copy to a new PC does (copy to the new place, old place gone) and
# writes <Root>\expected.tsv: name, kind, expected target ("-" when the right answer is "leave it and say so").
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Root | Out-Null
$R = (Resolve-Path $Root).Path; $old = "$R\Users\olduser"; $new = "$R\Users\newuser"
$shell = New-Object -ComObject WScript.Shell
$backup = New-Item -ItemType Directory -Force "$R\backup"; $rows = @(); $moves = @()
function Add-Case($name, $kind, $oldPath, $newPaths, $expected) {
  New-Item -ItemType Directory -Force (Split-Path $oldPath) | Out-Null
  Set-Content -Encoding ascii $oldPath "synthetic $name"
  $l = $shell.CreateShortcut("$($backup.FullName)\$name.lnk"); $l.TargetPath = $oldPath; $l.WorkingDirectory = (Split-Path $oldPath); $l.Save()
  $script:moves += ,@($oldPath, $newPaths); $script:rows += "$name.lnk`t$kind`t$expected"
}
for ($i = 0; $i -lt 10; $i++) { $p = "$R\Shared\file$i.txt"; Add-Case "ok$i" 'still valid' $p @($p) $p }
for ($i = 0; $i -lt 20; $i++) { $n = "$new\Documents\Projects\p$i\report.docx"; Add-Case "home$i" 'new user name' "$old\Documents\Projects\p$i\report.docx" @($n) $n }
for ($i = 0; $i -lt 20; $i++) { $n = "$new\OneDrive - Contoso\Documents\Plans\plan$i.xlsx"; Add-Case "onedrive$i" 'new user name + OneDrive Documents' "$old\Documents\Plans\plan$i.xlsx" @($n) $n }
for ($i = 0; $i -lt 10; $i++) { $n = "$R\Program Files (x86)\Vendor$i\app.exe"; Add-Case "x86$i" 'Program Files (x86)' "$R\Program Files\Vendor$i\app.exe" @($n) $n }
for ($i = 0; $i -lt 15; $i++) { $n = "$R\Tools\Viewer$i 2.4\viewer.exe"; Add-Case "version$i" 'newer version folder' "$R\Tools\Viewer$i 2.1\viewer.exe" @($n) $n }
for ($i = 0; $i -lt 15; $i++) { $n = "$new\AppData\Local\Tool$i-1.10.2\tool.exe"; Add-Case "combo$i" 'new user name + newer version' "$old\AppData\Local\Tool$i-1.9.0\tool.exe" @($n) $n }
for ($i = 0; $i -lt 10; $i++) { Add-Case "ambiguous$i" 'two newer versions (ambiguous)' "$R\Tools\Edit$i 1.0\edit.exe" @("$R\Tools\Edit$i 1.1\edit.exe", "$R\Tools\Edit$i 2.0\edit.exe") '-' }
for ($i = 0; $i -lt 10; $i++) { Add-Case "missing$i" 'not migrated (missing)' "$old\Downloads\gone$i.zip" @() '-' }
# Migrate: copy to new places, then remove the old ones (a copy to a new PC keeps no file identity).
foreach ($m in $moves) {
  foreach ($n in $m[1]) { if ($n -ne $m[0]) { New-Item -ItemType Directory -Force (Split-Path $n) | Out-Null; Copy-Item $m[0] $n } }
  if (-not ($m[1] -contains $m[0])) { Remove-Item $m[0] }
}
Get-ChildItem $R -Recurse -Directory | Sort-Object { $_.FullName.Length } -Descending | Where-Object { -not (Get-ChildItem $_.FullName -Force) } | Remove-Item
$rows | Set-Content -Encoding utf8 "$R\expected.tsv"
"$($rows.Count) shortcuts in $($backup.FullName); old home $old; new home $new"
