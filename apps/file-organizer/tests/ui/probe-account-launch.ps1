# TEMPORARY diagnostic, to be deleted before this branch merges. Tries several Start-Process -Credential forms for a new
# standard account and records which ones start the process and run a command as that account.
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Out = (Join-Path (Get-Location).Path 'ui-capture\file-organizer\drive')
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryAccount.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
Assert-FoundryElevated -Reason 'This probe creates a standard account, so it'
$tag = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$account = New-FoundryStandardAccount -Tag $tag
$sandbox = New-FoundryAccountSandbox -Tag $tag -Account $account.Name -Prefix 'FoundryProbe'
$full = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$cmdExe = Join-Path $env:SystemRoot 'System32\cmd.exe'
$results = [ordered]@{ account = $account.Name; workDir = $sandbox.Work }
$processes = [Collections.Generic.List[object]]::new()

function Get-Encoded([string]$text) { [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($text)) }
function Get-Writer([string]$path) { "[IO.File]::WriteAllText('$path', `$env:USERNAME)" }

function Try-Launch([string]$name, [string]$file, $argumentList, [string]$workDir, [string]$marker, [string]$windowStyle, [int]$waitMs = 20000) {
  $start = @{ FilePath = $file; Credential = $account.Credential; PassThru = $true }
  if ($null -ne $argumentList) { $start.ArgumentList = $argumentList }
  if ($workDir) { $start.WorkingDirectory = $workDir }
  if ($windowStyle) { $start.WindowStyle = $windowStyle }
  try {
    $p = Start-Process @start
    $processes.Add($p)
    $exited = $p.WaitForExit($waitMs)
    $code = if ($exited) { $p.ExitCode } else { $null }
    $results[$name] = [ordered]@{ started = $true; exitedWithinWait = $exited; exitCode = $code; markerWritten = [bool]($marker -and (Test-Path -LiteralPath $marker)) }
  } catch {
    $results[$name] = [ordered]@{ started = $false; error = "$($_.Exception.GetType().FullName): $($_.Exception.Message)"; hresult = $_.Exception.HResult }
  }
}

try {
  $m = @{}
  foreach ($k in 'relative-string', 'full-string', 'full-array', 'full-hidden', 'full-noworkdir', 'full-results-dir', 'cmd-string', 'full-noargs') {
    $m[$k] = Join-Path $sandbox.Work "$k.txt"
  }
  Try-Launch 'relative-string' 'powershell.exe' "-NoProfile -NonInteractive -EncodedCommand $(Get-Encoded (Get-Writer $m['relative-string']))" $sandbox.Work $m['relative-string'] $null
  Try-Launch 'full-string' $full "-NoProfile -NonInteractive -EncodedCommand $(Get-Encoded (Get-Writer $m['full-string']))" $sandbox.Work $m['full-string'] $null
  Try-Launch 'full-array' $full @('-NoProfile', '-NonInteractive', '-EncodedCommand', (Get-Encoded (Get-Writer $m['full-array']))) $sandbox.Work $m['full-array'] $null
  Try-Launch 'full-hidden' $full "-NoProfile -NonInteractive -EncodedCommand $(Get-Encoded (Get-Writer $m['full-hidden']))" $sandbox.Work $m['full-hidden'] 'Hidden'
  Try-Launch 'full-noworkdir' $full "-NoProfile -NonInteractive -EncodedCommand $(Get-Encoded (Get-Writer $m['full-noworkdir']))" '' $m['full-noworkdir'] $null
  Try-Launch 'full-results-dir' $full "-NoProfile -NonInteractive -EncodedCommand $(Get-Encoded (Get-Writer $m['full-results-dir']))" $sandbox.Results (Join-Path $sandbox.Work 'full-results-dir.txt') $null
  Try-Launch 'cmd-string' $cmdExe "/c echo %USERNAME%> `"$($m['cmd-string'])`"" $sandbox.Work $m['cmd-string'] $null
  Try-Launch 'full-noargs' $full $null $sandbox.Work $null $null 3000
} finally {
  foreach ($p in $processes) { try { if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } } catch {} }
  $results['removedAccount'] = Remove-FoundryStandardAccount -Account $account
  Remove-Item -LiteralPath $sandbox.Root -Recurse -Force -ErrorAction SilentlyContinue
  $results | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $Out 'probe-account-launch.json') -Encoding utf8
}
