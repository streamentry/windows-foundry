param([string]$Root)
# Windows' own answer to a broken shortcut: ShellLinkObject.Resolve (what Explorer does when you open one), with
# no UI and no update, on a copy of the backup. Records what each shortcut would then open.
$R = (Resolve-Path $Root).Path; $copy = "$R\resolve-copy"; New-Item -ItemType Directory -Force $copy | Out-Null
Copy-Item "$R\backup\*.lnk" $copy
$sh = New-Object -ComObject Shell.Application; $folder = $sh.Namespace($copy)
$right = 0; $wrong = 0; $none = 0; $leftAlone = 0; $byKind = @{}
foreach ($e in Import-Csv "$R\expected.tsv" -Delimiter "`t" -Header name, kind, expected) {
  $link = $folder.ParseName($e.name).GetLink
  try { $link.Resolve(1 + 8 + (3000 -shl 16)) | Out-Null } catch { }
  $got = $link.Path; $exists = $got -and (Test-Path -LiteralPath $got)
  $ok = if ($e.expected -eq '-') { -not $exists } else { $got -eq $e.expected }
  if ($ok) { $right++ } elseif ($exists) { $wrong++ } else { $none++ }
  if (-not $byKind[$e.kind]) { $byKind[$e.kind] = @(0, 0) }; $byKind[$e.kind][0]++; if ($ok) { $byKind[$e.kind][1]++ }
  if (-not $ok -and $exists) { "  wrong: $($e.name) ($($e.kind)) -> $($got.Replace($R, '<root>'))" }
}
"WINDOWS RESOLVE: correct $right/110, opened a different existing file $wrong, still broken $none"
$byKind.GetEnumerator() | Sort-Object Name | ForEach-Object { "  $($_.Name): $($_.Value[1])/$($_.Value[0])" }
