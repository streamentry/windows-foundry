# TEMPORARY diagnostic, to be deleted before this branch merges. Tries Start-Process -Credential forms for a new standard account
# and records which ones start the process and run a command as that account. Accepts the parameters that msix-smoke.ps1 passes.
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$AppUserModelId = '',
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
$results = [ordered]@{ account = $account.Name; pwsh = $PSVersionTable.PSVersion.ToString(); envBlockChars = (Get-ChildItem Env: | ForEach-Object { $_.Name.Length + ([string]$_.Value).Length + 2 } | Measure-Object -Sum).Sum }
$processes = [Collections.Generic.List[object]]::new()

function Get-Encoded([string]$text) { [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($text)) }
function Get-Writer([string]$path) { "[IO.File]::WriteAllText('$path', `$env:USERNAME)" }
function Get-Padded([string]$text, [int]$length) { $text + "`n# " + ('x' * $length) }

function Try-Launch([string]$name, [string]$file, [string]$argumentList, [string]$marker, [string]$windowStyle) {
  $start = @{ FilePath = $file; ArgumentList = $argumentList; Credential = $account.Credential; WorkingDirectory = $sandbox.Work; PassThru = $true }
  if ($windowStyle) { $start.WindowStyle = $windowStyle }
  try {
    $p = Start-Process @start
    $processes.Add($p)
    $exited = $p.WaitForExit(30000)
    $results[$name] = [ordered]@{ started = $true; exitedWithinWait = $exited; exitCode = $(if ($exited) { $p.ExitCode } else { $null }); markerWritten = [bool](Test-Path -LiteralPath $marker); argumentChars = $argumentList.Length }
  } catch {
    $results[$name] = [ordered]@{ started = $false; error = "$($_.Exception.GetType().FullName): $($_.Exception.Message)"; hresult = $_.Exception.HResult; argumentChars = $argumentList.Length }
  }
}

try {
  $shortMarker = Join-Path $sandbox.Work 'short-encoded.txt'
  $longMarker = Join-Path $sandbox.Work 'long-encoded.txt'
  $hiddenMarker = Join-Path $sandbox.Work 'short-hidden.txt'
  $fileMarker = Join-Path $sandbox.Work 'file-script-long.txt'
  Try-Launch 'short-encoded' $full "-NoProfile -NonInteractive -EncodedCommand $(Get-Encoded (Get-Writer $shortMarker))" $shortMarker $null
  Try-Launch 'long-encoded' $full "-NoProfile -NonInteractive -EncodedCommand $(Get-Encoded (Get-Padded (Get-Writer $longMarker) 3000))" $longMarker $null
  Try-Launch 'short-hidden' $full "-NoProfile -NonInteractive -EncodedCommand $(Get-Encoded (Get-Writer $hiddenMarker))" $hiddenMarker 'Hidden'
  $scriptPath = Join-Path $sandbox.Control 'probe-long.ps1'
  Set-Content -LiteralPath $scriptPath -Value (Get-Padded (Get-Writer $fileMarker) 3000) -Encoding utf8
  Try-Launch 'file-script-long' $full "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$scriptPath`"" $fileMarker $null
} finally {
  foreach ($p in $processes) { try { if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } } catch {} }
  $results['removedAccount'] = Remove-FoundryStandardAccount -Account $account
  Remove-Item -LiteralPath $sandbox.Root -Recurse -Force -ErrorAction SilentlyContinue
  $results | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $Out 'probe-account-launch.json') -Encoding utf8
}
exit 0
