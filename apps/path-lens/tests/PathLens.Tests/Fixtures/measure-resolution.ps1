param([Parameter(Mandatory)][string]$Root, [Parameter(Mandatory)][string]$Out, [int]$Set = 1)
# Stages synthetic command-resolution cases with marker programs and records what really runs in cmd.exe and
# Windows PowerShell 5.1, plus what where.exe and Get-Command report in the same environment.
# Only marker programs created here are executed. Refuses to reuse an existing folder.
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Root) { throw "Fixture root already exists: $Root" }
New-Item -ItemType Directory $Root | Out-Null
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$marker = Join-Path $Root 'marker.exe'
Set-Content -Encoding ascii (Join-Path $Root 'marker.cs') 'class M { static void Main() { System.Console.WriteLine("MARK:" + System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName); } }'
& $csc /nologo /out:$marker (Join-Path $Root 'marker.cs') | Out-Null

function Put([string]$path) {
  New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
  switch ([IO.Path]::GetExtension($path).ToLowerInvariant()) {
    '.exe' { Copy-Item $marker $path }
    { $_ -in '.cmd', '.bat' } { Set-Content -Encoding ascii $path '@echo MARK:%~f0' }
    '.ps1' { Set-Content -Encoding ascii $path '"MARK:$PSCommandPath"' }
  }
}

# Each setup: files (relative to the case folder), PATH entries ({C} = case folder), command, cwd, optional PATHEXT/vars.
$setups = @(
  @{ Id = 'duplicate';        Files = 'A\tool.exe', 'B\tool.exe';               Path = '{C}\A;{C}\B';        Cmd = 'tool' }
  @{ Id = 'pathext-same-dir'; Files = 'A\tool.cmd', 'A\tool.exe';               Path = '{C}\A';              Cmd = 'tool' }
  @{ Id = 'earlier-dir-cmd';  Files = 'A\tool.cmd', 'B\tool.exe';               Path = '{C}\A;{C}\B';        Cmd = 'tool' }
  @{ Id = 'explicit-ext';     Files = 'A\tool.exe', 'B\tool.cmd';               Path = '{C}\A;{C}\B';        Cmd = 'tool.cmd' }
  @{ Id = 'cwd-and-path';     Files = 'W\tool.exe', 'A\tool.exe';               Path = '{C}\A';              Cmd = 'tool'; Cwd = 'W' }
  @{ Id = 'cwd-only';         Files = 'W\tool.exe', 'A\other.exe';              Path = '{C}\A';              Cmd = 'tool'; Cwd = 'W' }
  @{ Id = 'ps1-earlier-dir';  Files = 'A\tool.ps1', 'B\tool.exe';               Path = '{C}\A;{C}\B';        Cmd = 'tool' }
  @{ Id = 'ps1-same-dir';     Files = 'A\tool.ps1', 'A\tool.exe';               Path = '{C}\A';              Cmd = 'tool' }
  @{ Id = 'alias-sort';       Files = 'A\sort.exe';                             Path = '{C}\A';              Cmd = 'sort' }
  @{ Id = 'alias-where';      Files = 'A\where.exe';                            Path = '{C}\A';              Cmd = 'where' }
  @{ Id = 'builtin-dir';      Files = 'A\dir.exe';                              Path = '{C}\A';              Cmd = 'dir' }
  @{ Id = 'builtin-type';     Files = 'A\type.exe';                             Path = '{C}\A';              Cmd = 'type' }
  @{ Id = 'function-mkdir';   Files = 'A\mkdir.exe';                            Path = '{C}\A';              Cmd = 'mkdir' }
  @{ Id = 'function-more';    Files = 'A\more.exe';                             Path = '{C}\A';              Cmd = 'more' }
  @{ Id = 'quoted-entry';     Files = 'A x\tool.exe', 'B\tool.exe';             Path = '"{C}\A x";{C}\B';    Cmd = 'tool' }
  @{ Id = 'forward-slash';    Files = 'A\tool.exe', 'B\tool.exe';               Path = '{C}/A/;{C}\B';       Cmd = 'tool' }
  @{ Id = 'relative-entry';   Files = 'W\rel\tool.exe', 'B\tool.exe';           Path = 'rel;{C}\B';          Cmd = 'tool'; Cwd = 'W' }
  @{ Id = 'dot-entry';        Files = 'W\tool.exe', 'B\tool.exe';               Path = '{C}\B;.';            Cmd = 'tool'; Cwd = 'W' }
  @{ Id = 'unexpanded-var';   Files = 'A\tool.exe', 'B\tool.exe';               Path = '%FOUNDRY_FIX%;{C}\B'; Cmd = 'tool'; Vars = @{ FOUNDRY_FIX = '{C}\A' } }
  @{ Id = 'dir-named-exe';    Files = 'A\tool.exe\keep.txt', 'B\tool.exe';      Path = '{C}\A;{C}\B';        Cmd = 'tool' }
  @{ Id = 'custom-pathext';   Files = 'A\tool.cmd', 'A\tool.exe';               Path = '{C}\A';              Cmd = 'tool'; PathExt = '.CMD;.EXE' }
  @{ Id = 'empty-entries';    Files = 'B\tool.exe';                             Path = ';;{C}\B;';           Cmd = 'tool' }
)

if ($Set -eq 2) { $setups = @(
  @{ Id = 'builtin-echo';      Files = 'A\echo.exe';                         Path = '{C}\A';               Cmd = 'echo' }
  @{ Id = 'builtin-copy';      Files = 'A\copy.exe';                         Path = '{C}\A';               Cmd = 'copy' }
  @{ Id = 'builtin-cls';       Files = 'A\cls.exe';                          Path = '{C}\A';               Cmd = 'cls' }
  @{ Id = 'alias-cat';         Files = 'A\cat.exe';                          Path = '{C}\A';               Cmd = 'cat' }
  @{ Id = 'alias-ls';          Files = 'A\ls.exe';                           Path = '{C}\A';               Cmd = 'ls' }
  @{ Id = 'alias-diff';        Files = 'A\diff.exe';                         Path = '{C}\A';               Cmd = 'diff' }
  @{ Id = 'alias-curl';        Files = 'A\curl.exe';                         Path = '{C}\A';               Cmd = 'curl' }
  @{ Id = 'function-help';     Files = 'A\help.exe';                         Path = '{C}\A';               Cmd = 'help' }
  @{ Id = 'bat-vs-cmd';        Files = 'A\tool.cmd', 'A\tool.bat';           Path = '{C}\A';               Cmd = 'tool' }
  @{ Id = 'com-vs-exe';        Files = 'A\tool.exe', 'B\tool.cmd';           Path = '{C}\B;{C}\A';         Cmd = 'tool' }
  @{ Id = 'explicit-exe';      Files = 'A\tool.cmd', 'B\tool.exe';           Path = '{C}\A;{C}\B';         Cmd = 'tool.exe' }
  @{ Id = 'upper-command';     Files = 'A\tool.exe', 'B\tool.exe';           Path = '{C}\B;{C}\A';         Cmd = 'TOOL' }
  @{ Id = 'trailing-sep';      Files = 'A\tool.exe', 'B\tool.exe';           Path = '{C}\A\;{C}\B';        Cmd = 'tool' }
  @{ Id = 'trailing-space';    Files = 'A\tool.exe', 'B\tool.exe';           Path = '{C}\A ;{C}\B';        Cmd = 'tool' }
  @{ Id = 'dotdot-entry';      Files = 'up\tool.exe', 'B\tool.exe';          Path = '..\up;{C}\B';         Cmd = 'tool'; Cwd = 'W' }
  @{ Id = 'cwd-ps1';           Files = 'W\tool.ps1', 'A\tool.cmd';           Path = '{C}\A';               Cmd = 'tool'; Cwd = 'W' }
  @{ Id = 'cwd-cmd-vs-exe';    Files = 'W\tool.cmd', 'A\tool.exe';           Path = '{C}\A';               Cmd = 'tool'; Cwd = 'W' }
  @{ Id = 'ps1-later-dir';     Files = 'A\tool.exe', 'B\tool.ps1';           Path = '{C}\A;{C}\B';         Cmd = 'tool' }
  @{ Id = 'same-folder-twice'; Files = 'A\tool.cmd', 'B\tool.exe';           Path = '{C}\B;{C}\A;{C}\B';   Cmd = 'tool' }
  @{ Id = 'pathext-no-exe';    Files = 'A\tool.exe', 'B\tool.cmd';           Path = '{C}\A;{C}\B';         Cmd = 'tool'; PathExt = '.CMD;.BAT' }
  @{ Id = 'quoted-ps-skip';    Files = 'Q q\tool.cmd';                       Path = '"{C}\Q q"';           Cmd = 'tool' }
  @{ Id = 'nothing';           Files = 'A\other.exe';                        Path = '{C}\A';               Cmd = 'tool' }
) }

function Invoke-In([string]$exe, [string]$arguments, [hashtable]$env, [string]$cwd) {
  $psi = [Diagnostics.ProcessStartInfo]::new($exe, $arguments)
  $psi.UseShellExecute = $false; $psi.RedirectStandardOutput = $true; $psi.RedirectStandardError = $true; $psi.WorkingDirectory = $cwd
  foreach ($k in @($psi.EnvironmentVariables.Keys)) { if ($k -notin 'SystemRoot', 'windir', 'TEMP', 'TMP', 'USERPROFILE', 'LOCALAPPDATA', 'APPDATA', 'PSModulePath', 'ComSpec', 'SystemDrive', 'ProgramFiles', 'ProgramData') { $psi.EnvironmentVariables.Remove($k) | Out-Null } }
  foreach ($k in $env.Keys) { $psi.EnvironmentVariables[$k] = $env[$k] }
  $p = [Diagnostics.Process]::Start($psi)
  $o = $p.StandardOutput.ReadToEnd(); $e = $p.StandardError.ReadToEnd()
  if (-not $p.WaitForExit(30000)) { $p.Kill(); return 'TIMEOUT' }
  return ($o + $e)
}
function Mark([string]$text) { if ($text -match 'MARK:(.+)') { return $Matches[1].Trim() } else { return $null } }

$rows = [Collections.Generic.List[string]]::new()
$rows.Add("id`tshell`tcommand`truns`twhere_first`tgetcommand_first`tpath`tcwd`tpathext")
foreach ($s in $setups) {
  $case = Join-Path $Root $s.Id
  foreach ($f in $s.Files) { if ($f -like '*\tool.exe\keep.txt') { New-Item -ItemType Directory -Force (Join-Path $case (Split-Path $f)) | Out-Null; Set-Content (Join-Path $case $f) 'x' } else { Put (Join-Path $case $f) } }
  $cwd = if ($s.Cwd) { Join-Path $case $s.Cwd } else { $case }
  New-Item -ItemType Directory -Force $cwd | Out-Null
  $path = $s.Path.Replace('{C}', $case)
  $pathext = if ($s.PathExt) { $s.PathExt } else { '.COM;.EXE;.BAT;.CMD;.VBS;.VBE;.JS;.JSE;.WSF;.WSH;.MSC' }
  $env = @{ PATH = $path; PATHEXT = $pathext }
  if ($s.Vars) { foreach ($k in $s.Vars.Keys) { $env[$k] = $s.Vars[$k].Replace('{C}', $case) } }
  $where = Invoke-In 'C:\Windows\System32\where.exe' $s.Cmd $env $cwd
  $whereFirst = (($where -split "`r?`n") | Where-Object { $_ -match '^[A-Za-z]:\\' } | Select-Object -First 1)
  if (-not $whereFirst) { $whereFirst = 'none' }
  $cmdOut = Invoke-In 'C:\Windows\System32\cmd.exe' "/d /c $($s.Cmd)" $env $cwd
  $cmdRuns = Mark $cmdOut; if (-not $cmdRuns) { $cmdRuns = if ($cmdOut -match 'is not recognized') { 'not-found' } else { 'builtin' } }
  $ps = 'C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe'
  $run = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes("`$null | & { $($s.Cmd) }"))
  $psOut = Invoke-In $ps "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand $run" $env $cwd
  $psRuns = Mark $psOut; if (-not $psRuns) { $psRuns = if ($psOut -match 'is not recognized') { 'not-found' } else { 'not-a-file' } }
  $q = "`$c = Get-Command '$($s.Cmd)' -ErrorAction SilentlyContinue | Select-Object -First 1; if (`$c) { `"`$(`$c.CommandType):`$(if (`$c.Path) { `$c.Path } else { `$c.Definition })`" } else { 'none' }"
  $gc = Invoke-In $ps "-NoProfile -NonInteractive -EncodedCommand $([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($q)))" $env $cwd
  $gc = ($gc -split "`r?`n" | Where-Object { $_ } | Select-Object -First 1)
  $rows.Add("$($s.Id)`tcmd`t$($s.Cmd)`t$cmdRuns`t$whereFirst`t-`t$path`t$cwd`t$pathext")
  $rows.Add("$($s.Id)`tpowershell`t$($s.Cmd)`t$psRuns`t$whereFirst`t$gc`t$path`t$cwd`t$pathext")
}
$rows | Set-Content -Encoding utf8 $Out
"cases=$($rows.Count - 1)"
