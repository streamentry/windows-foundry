param([Parameter(Mandatory)][string]$Root, [string]$Out)
# Builds the seeded command-resolution cases, asks the real shells what they run, and writes resolution-cases.json for
# ResolutionBenchmarkTests. Synthetic folders under $Root only; the user's PATH and registry are never changed.
# Ground truth: cmd runs harmless stubs that print their own path; PowerShell is asked with Get-Command (no -All), which
# resolves without running anything. App-alias cases are PowerShell-only so the Store alias is never started.
$ErrorActionPreference = 'Stop'
if (-not $Out) { $Out = Join-Path $PSScriptRoot 'resolution-cases.json' }
$Root = [IO.Path]::GetFullPath($Root)
Remove-Item -Recurse -Force $Root -ErrorAction SilentlyContinue
New-Item -ItemType Directory $Root | Out-Null
$csc = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$stub = Join-Path $Root 'stub.exe'
Set-Content (Join-Path $Root 'stub.cs') 'class P { static void Main() { System.Console.WriteLine("RAN " + System.Reflection.Assembly.GetEntryAssembly().Location); } }'
& $csc /nologo /out:$stub (Join-Path $Root 'stub.cs') | Out-Null
$cmdExe = "$env:SystemRoot\System32\cmd.exe"; $whereExe = "$env:SystemRoot\System32\where.exe"
$psExe = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
$wa = "$env:LOCALAPPDATA\Microsoft\WindowsApps"
$defaultExt = '.COM;.EXE;.BAT;.CMD;.VBS;.VBE;.JS;.JSE;.WSF;.WSH;.MSC'

function Put($rel) {
  $p = Join-Path $Root $rel; New-Item -ItemType Directory -Force (Split-Path $p) | Out-Null
  switch ([IO.Path]::GetExtension($p).ToLower()) {
    '.exe' { Copy-Item $stub $p } { $_ -in '.cmd', '.bat' } { Set-Content $p '@echo RAN %~f0' -Encoding ascii }
    default { Set-Content $p 'not a program' -Encoding ascii } }
}
function Tok($s) { if ($null -eq $s) { return $null }; $s.Replace($Root, '{R}').Replace($wa, '{WA}') }
function Abs($s) { if ($null -eq $s) { return $null }; $s.Replace('{R}', $Root).Replace('{WA}', $wa) }
function With-Env($path, $ext, $cwd, $skip, [scriptblock]$body) {
  $saved = $env:PATH, $env:PATHEXT, $env:NoDefaultCurrentDirectoryInExePath
  $env:PATH = $path; $env:PATHEXT = $ext
  if ($skip) { $env:NoDefaultCurrentDirectoryInExePath = '1' } else { Remove-Item Env:NoDefaultCurrentDirectoryInExePath -ErrorAction SilentlyContinue }
  Push-Location $cwd
  try { & $body } finally {
    Pop-Location; $env:PATH, $env:PATHEXT = $saved[0], $saved[1]
    if ($saved[2]) { $env:NoDefaultCurrentDirectoryInExePath = $saved[2] } else { Remove-Item Env:NoDefaultCurrentDirectoryInExePath -ErrorAction SilentlyContinue } }
}
function Cmd-Truth($name) {
  $ErrorActionPreference = 'Continue'
  $o = (& $cmdExe /d /c "$name 2>&1") -join "`n"
  if ($o -match '^RAN (.+)$') { return $Matches[1].Trim() }
  if ($o -match 'is not recognized') { return 'none' }
  "shell:$name"
}
function Cmd-Where($name) { $ErrorActionPreference = 'Continue'; $o = @(& $whereExe $name 2>$null); if ($o.Count) { $o[0] } else { 'none' } }
function Ps-Query($name, $prefix) {
  $ErrorActionPreference = 'Continue'
  $script = "$prefix; `$c = Get-Command '$name' -ErrorAction SilentlyContinue | Select-Object -First 1; " +
    "if (-not `$c) { 'FIRST none' } elseif (`$c.CommandType -in 'Application','ExternalScript') { 'FIRST ' + `$c.Source } else { 'FIRST shell:' + `$c.CommandType + ' ' + `$c.Name }; " +
    "Get-Command '$name' -All -ErrorAction SilentlyContinue | Where-Object { `$_.CommandType -notin 'Application','ExternalScript' } | ForEach-Object { 'CMD ' + `$_.CommandType + ' ' + `$_.Name }"
  $lines = @(& $psExe -NoProfile -NonInteractive -Command $script)
  $first = ($lines | Where-Object { $_ -like 'FIRST *' } | Select-Object -First 1).Substring(6)
  if ($first -notlike 'shell:*' -and $first -ne 'none' -and -not [IO.Path]::IsPathRooted($first)) { $first = [IO.Path]::GetFullPath((Join-Path (Get-Location) $first)) }
  [pscustomobject]@{ First = $first; Commands = @($lines | Where-Object { $_ -like 'CMD *' } | ForEach-Object { $_.Substring(4) }) }
}

$cases = [Collections.Generic.List[object]]::new()
function Case($id, $shell, $what, $command, $files, $session, [string]$system = $null, [string]$user = $null, [string]$cwd = '{R}\home',
              [switch]$SkipCwd, [string]$prefix = '$null') {
  foreach ($f in $files) { if ($f -notlike '{WA}*') { Put $f } }
  New-Item -ItemType Directory -Force (Abs $cwd), (Join-Path $Root 'home') | Out-Null
  $question = if ($null -ne $system -and $system -ne '') { 'new' } else { 'session' }
  $sessionAbs = Abs $session; $cwdAbs = Abs $cwd
  if ($shell -eq 'cmd') {
    $native = With-Env $sessionAbs $defaultExt $cwdAbs $SkipCwd { Cmd-Where $command }
    $truthPath = if ($question -eq 'new') { (Abs $system) + ';' + (Abs $user) } else { $sessionAbs }
    $truthCwd = if ($question -eq 'new') { Join-Path $Root 'home' } else { $cwdAbs }
    $truth = With-Env $truthPath $defaultExt $truthCwd ($SkipCwd -and $question -eq 'session') { Cmd-Truth $command }
    $commands = @()
  } else {
    $s = With-Env $sessionAbs $defaultExt $cwdAbs $false { Ps-Query $command $prefix }
    $native = $s.First; $commands = $s.Commands
    $truth = if ($question -eq 'new') { (With-Env ((Abs $system) + ';' + (Abs $user)) $defaultExt (Join-Path $Root 'home') $false { Ps-Query $command '$null' }).First } else { $s.First }
  }
  $cases.Add([ordered]@{ id = $id; shell = $shell; question = $question; what = $what; command = $command; files = @($files)
    sessionPath = $session; system = $system; user = $user; cwd = $cwd; skipCurrentFolder = [bool]$SkipCwd
    shellCommands = @($commands); truth = (Tok $truth); native = (Tok $native) })
}

# cmd
Case c01 cmd 'Same name in two folders' tool 'c01\a\tool.exe', 'c01\b\tool.exe' '{R}\c01\a;{R}\c01\b'
Case c02 cmd '.exe and .cmd in one folder' tool 'c02\m\tool.cmd', 'c02\m\tool.exe' '{R}\c02\m'
Case c03 cmd '.bat and .cmd in one folder' tool 'c03\n\tool.bat', 'c03\n\tool.cmd' '{R}\c03\n'
Case c04 cmd '.bat in an earlier folder, .exe later' tool 'c04\b\tool.bat', 'c04\c\tool.exe' '{R}\c04\b;{R}\c04\c'
Case c05 cmd 'Current folder has the name' tool 'c05\cwd\tool.exe', 'c05\p\tool.exe' '{R}\c05\p' -cwd '{R}\c05\cwd'
Case c06 cmd 'Current folder skipped by NoDefaultCurrentDirectoryInExePath' tool 'c06\cwd\tool.exe', 'c06\p\tool.exe' '{R}\c06\p' -cwd '{R}\c06\cwd' -SkipCwd
Case c07 cmd 'Quoted folder with a space' tool 'c07\q q\tool.exe', 'c07\p\tool.exe' '"{R}\c07\q q";{R}\c07\p'
Case c08 cmd 'Entry with spaces around it' tool 'c08\a\tool.exe', 'c08\p\tool.exe' ' {R}\c08\a ;{R}\c08\p'
Case c09 cmd 'Unexpanded variable entry' tool 'c09\p\tool.exe' '%WF_UNDEFINED%;{R}\c09\p'
Case c10 cmd 'Relative entry' tool 'c10\rel\tool.exe' 'rel;{R}\c10\empty' -cwd '{R}\c10'
Case c11 cmd 'Typed with an extension' tool.cmd 'c11\a\tool.exe', 'c11\m\tool.cmd' '{R}\c11\a;{R}\c11\m'
Case c12 cmd 'Built-in command with a file of the same name' ver 'c12\v\ver.exe' '{R}\c12\v'
Case c13 cmd 'Only a PowerShell script exists' tool 'c13\h\tool.ps1' '{R}\c13\h'
Case c14 cmd 'Not found' nothere 'c14\a\tool.exe' '{R}\c14\a'
Case c15 cmd 'New terminal: PATH changed since this one opened' tool 'c15\old\tool.exe', 'c15\new\tool.exe' '{R}\c15\old' -system '{R}\c15\new' -user ''
Case c16 cmd 'New terminal: system PATH beats user PATH' python 'c16\sysold\python.exe', 'c16\usernew\python.exe' '{R}\c16\sysold;{R}\c16\usernew' -system '{R}\c16\sysold' -user '{R}\c16\usernew'
Case c17 cmd 'New terminal: folder added to user PATH' tool 'c17\userbin\tool.exe' '{R}\c17\empty' -system '{R}\c17\empty' -user '{R}\c17\userbin'
# Windows PowerShell 5.1
Case p01 ps '.exe and .ps1 in one folder' tool 'p01\a\tool.exe', 'p01\a\tool.ps1' '{R}\p01\a'
Case p02 ps 'npm-style folder: no extension, .cmd and .ps1' tool 'p02\n\tool', 'p02\n\tool.cmd', 'p02\n\tool.ps1' '{R}\p02\n'
Case p03 ps 'File without extension in an earlier folder' tool 'p03\f\tool', 'p03\g\tool.exe' '{R}\p03\f;{R}\p03\g'
Case p04 ps 'File without extension and .exe in one folder' tool 'p04\i\tool', 'p04\i\tool.exe' '{R}\p04\i'
Case p05 ps 'Only the current folder has the name' tool 'p05\cwd\tool.exe' '{R}\p05\empty' -cwd '{R}\p05\cwd'
Case p06 ps 'Quoted folder entry' tool 'p06\q q\tool.exe', 'p06\p\tool.exe' '"{R}\p06\q q";{R}\p06\p'
Case p07 ps 'Entry with spaces around it' tool 'p07\a\tool.exe', 'p07\p\tool.exe' ' {R}\p07\a ;{R}\p07\p'
Case p08 ps 'where is an alias' where 'p08\sys\where.exe' '{R}\p08\sys'
Case p09 ps 'sc is an alias' sc 'p09\sys\sc.exe' '{R}\p09\sys'
Case p10 ps 'Function defined in this session' tool 'p10\a\tool.exe' '{R}\p10\a' -prefix 'function tool { }'
Case p11 ps 'Store app alias before a real install' python '{WA}\python.exe', 'p11\k\python.exe' '{WA};{R}\p11\k'
Case p12 ps 'Real install before the Store app alias' python 'p12\k\python.exe', '{WA}\python.exe' '{R}\p12\k;{WA}'
Case p13 ps 'New terminal: PATH changed since this one opened' tool 'p13\old\tool.exe', 'p13\new\tool.exe' '{R}\p13\old' -system '{R}\p13\new' -user ''
Case p14 ps 'New terminal: system PATH beats user PATH' python 'p14\sysold\python.exe', 'p14\usernew\python.exe' '{R}\p14\sysold;{R}\p14\usernew' -system '{R}\p14\sysold' -user '{R}\p14\usernew'
Case p15 ps 'Relative entry' tool 'p15\rel\tool.exe' 'rel' -cwd '{R}\p15'
Case p16 ps 'Typed with an extension' tool.exe 'p16\h\tool.ps1', 'p16\a\tool.exe' '{R}\p16\h;{R}\p16\a'

[ordered]@{
  generated = (Get-Date -Format 'yyyy-MM-dd'); windows = [Environment]::OSVersion.Version.ToString()
  powershell = (& $psExe -NoProfile -Command '$PSVersionTable.PSVersion.ToString()'); pathExt = $defaultExt
  cases = $cases
} | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 $Out
"Wrote $($cases.Count) cases to $Out"
