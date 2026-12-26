<#
Store listing claim check (apps/local-ai-workbench/store/listing.json: "The text you compare is never uploaded."): the release
candidate with its telemetry endpoint allowed.

Builds the published x64 Native AOT exe with telemetry values (environment production, distribution direct) that point at a
loopback test endpoint with a key generated for this run. Then runs outbound-traffic.ps1 against that exe through the comparison
flow, with 127.0.0.1 allowed, and checks what the app sent:
  - every socket the app owns goes to the test endpoint (127.0.0.1 on the port this run chose), and at least one does;
  - every request is POST /v1/ingest, and every envelope decrypts with the run's key;
  - every batch has the allowlisted shape for the app windowsfoundry.localaiworkbench: lifecycle events only, numeric
    properties only, identifier text only, and none of the document text (the marker, the party and law words, the schedule
    name) or a user or computer name. At least one batch carries session_start or first_open.
The test endpoint is a self-signed certificate for 127.0.0.1 that this run trusts for the current user and removes again. The
key stays in memory and in the environment of the build; nothing prints it or writes it to a file. The owner's endpoint and key
are never read or used (AGENTS.md). Any failed step fails the drive.

Runs on GitHub's Windows runner under ui-capture.yml (drive apps/local-ai-workbench/tests/ui/outbound-release-candidate.ps1).
-Exe is accepted because ui-capture passes it, and is not used: this drive publishes its own telemetry-configured exe.
Writes <Out>\outbound-release-candidate.json. Exit code 0 means every check passed.
-SelfTest runs only the decryptor and batch-rule checks (no network, no certificate, no app). It works on any Windows PC.
#>

param(
  [string]$Exe = '',
  [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'document-change-release-candidate'),
  [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\TelemetryCapture.psm1') -Force
Invoke-TelemetrySelfTest
if ($SelfTest) { exit 0 }
if ($env:GITHUB_ACTIONS -ne 'true') {
  throw 'This check runs on GitHub Actions only: it trusts a test certificate for the current user while it runs. Use -SelfTest on a local PC.'
}

$version = '0.0.2'
$appSlug = 'local-ai-workbench'
$appId = 'windowsfoundry.localaiworkbench'
$manifest = Get-Content -LiteralPath (Join-Path $repo "apps\$appSlug\app.foundry.json") -Raw | ConvertFrom-Json
$exeName = [IO.Path]::GetFileNameWithoutExtension($manifest.entryProject) + '.exe'
$buildNames = @('FoundryTelemetryEndpoint', 'FoundryTelemetryKey', 'FoundryTelemetryKid', 'FoundryTelemetryEnvironment', 'FoundryTelemetryDistribution')
$kid = 'rc-test'
# Document text, identities and the app's own marker that must never appear in a batch. Matching is case-insensitive.
$canaries = @('TRAFFIC-MARKER', 'Ruritania', 'Freedonia', 'Schedule A', 'Provider shall', 'Governing law', $env:USERNAME, $env:COMPUTERNAME) |
  Where-Object { $_ -and $_.Length -ge 3 }

New-Item -ItemType Directory -Force -Path $Out | Out-Null
$keyBytes = New-Object byte[] 32
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($keyBytes)
$cert = $null
$trusted = $false
$failure = $null
$problems = New-Object System.Collections.Generic.List[string]
$report = [ordered]@{}
$cleanup = [ordered]@{}
$received = @()
$batches = 0
$eventNames = New-Object System.Collections.Generic.List[string]
$installIds = @{}

try {
  Write-Host 'Release candidate: creating the loopback test certificate.'
  $cert = New-TelemetryTestCertificate
  Write-Host 'Release candidate: trusting the test certificate on this runner (machine roots; removed afterwards).'
  Set-TelemetryTestTrust -Certificate $cert -WorkFolder $Out
  $trusted = $true
  Write-Host 'Release candidate: starting the loopback capture.'
  $port = Start-TelemetryCapture -Certificate $cert

  # The build reads these as MSBuild properties from the environment (Directory.Build.targets), never from the command line.
  $env:FoundryTelemetryEndpoint = "https://127.0.0.1:$port"
  $env:FoundryTelemetryKey = ConvertTo-Base64Url $keyBytes
  $env:FoundryTelemetryKid = $kid
  $env:FoundryTelemetryEnvironment = 'production'
  $env:FoundryTelemetryDistribution = 'direct'
  Write-Host 'Release candidate: publishing the telemetry-enabled x64 exe.'
  Push-Location $repo
  try {
    & python tools/foundry.py publish $appSlug --rid win-x64 --version $version
    $publishExit = $LASTEXITCODE
  } finally {
    Pop-Location
  }
  foreach ($name in $buildNames) { Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue }
  $report['publishExitCode'] = $publishExit
  if ($publishExit -ne 0) { throw "The release-candidate publish failed with exit code $publishExit." }
  $exe = Join-Path $repo "artifacts\$appSlug\$version\win-x64\$exeName"
  if (-not (Test-Path -LiteralPath $exe)) { throw 'The release-candidate exe is missing after the publish.' }

  # The comparison flow, as in outbound-traffic.ps1. Its watcher records every socket the app owns; only 127.0.0.1 is allowed
  # there, and the port is checked below.
  Write-Host 'Release candidate: running the comparison flow with the outbound watcher.'
  $driveOut = Join-Path $Out 'drive'
  & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'outbound-traffic.ps1') -Exe $exe -AllowRemote '127.0.0.1' -Out $driveOut
  $driveExit = $LASTEXITCODE
  $report['driveExitCode'] = $driveExit
  if ($driveExit -ne 0) { $problems.Add('the outbound drive failed; its log is in the drive output') }
  Stop-TelemetryCapture

  $driveSummary = Join-Path $driveOut 'outbound-traffic.json'
  if (Test-Path -LiteralPath $driveSummary) {
    $driveReport = Get-Content -LiteralPath $driveSummary -Raw | ConvertFrom-Json
    $sockets = @($driveReport.appSockets | Where-Object { $_ })
    $report['watcherPolls'] = $driveReport.watcher.Polls
    $report['watcherMeanPollMs'] = $driveReport.watcher.MeanPollMs
    $toEndpoint = @($sockets | Where-Object { $_ -match ('-> 127\.0\.0\.1:{0} ' -f $port) }).Count
    $report['appSockets'] = $sockets.Count
    $report['appSocketsToTestEndpoint'] = $toEndpoint
    if ($toEndpoint -lt 1) { $problems.Add('no socket of the app reached the test endpoint') }
    if ($sockets.Count -gt $toEndpoint) { $problems.Add("$($sockets.Count - $toEndpoint) socket(s) of the app went somewhere other than the test endpoint") }
  } else {
    $problems.Add('the drive wrote no socket summary')
  }

  $received = @([FoundryTelemetryTest.CaptureServer]::Requests.ToArray())
  foreach ($problem in [FoundryTelemetryTest.CaptureServer]::Problems.ToArray()) { $problems.Add("capture: $problem") }
  $index = 0
  foreach ($request in $received) {
    $index++
    if ($request.Method -ne 'POST' -or $request.Path -ne '/v1/ingest') {
      $problems.Add("request ${index} is not POST /v1/ingest")
      continue
    }
    try {
      $json = Open-IngestEnvelope -Body ([Text.Encoding]::UTF8.GetString($request.Body)) -Key $keyBytes -Kid $kid
    } catch {
      $problems.Add("request ${index} did not decrypt with the run's key")
      continue
    }
    $batches++
    foreach ($batchProblem in (Test-IngestBatch -Json $json -ExpectedApp $appId -ExpectedEnvironment 'production' -ExpectedDistribution 'direct' -Canaries $canaries)) {
      $problems.Add("batch ${index}: $batchProblem")
    }
    $batch = $json | ConvertFrom-Json
    foreach ($event in @($batch.events)) {
      $eventNames.Add([string]$event.name)
      $installIds[[string]$event.install_id] = $true
    }
  }
  $report['requests'] = $received.Count
  $report['batches'] = $batches
  $report['installIds'] = $installIds.Count
  if ($batches -lt 1) { $problems.Add('the app sent no telemetry batch to the test endpoint') }
  if ($batches -ge 1 -and @($eventNames | Where-Object { $_ -in 'session_start', 'first_open' }).Count -lt 1) {
    $problems.Add('no batch carries session_start or first_open')
  }
  $counts = [ordered]@{}
  foreach ($name in @($eventNames | Sort-Object -Unique)) { $counts[$name] = @($eventNames | Where-Object { $_ -eq $name }).Count }
  $report['eventCounts'] = $counts
} catch {
  $failure = $_.Exception.Message
  $problems.Add("the check stopped: $failure")
} finally {
  Stop-TelemetryCapture
  foreach ($name in $buildNames) { Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue }
  if ($trusted) {
    try {
      Set-TelemetryTestTrust -Certificate $cert -Remove -WorkFolder $Out
      $cleanup['testCertificateRemovedFromTrustedRoots'] = $true
    } catch {
      $cleanup['testCertificateRemovedFromTrustedRoots'] = $false
      $problems.Add('the test certificate could not be removed from the trusted roots')
    }
  }
  if ($cert) { Remove-Item -LiteralPath ('Cert:\CurrentUser\My\' + $cert.Thumbprint) -ErrorAction SilentlyContinue }
}

$result = if ($problems.Count -eq 0) { 'passed' } else { 'failed' }
$report['result'] = $result
$report['failure'] = $failure
$report['problems'] = @($problems)
$report['build'] = [ordered]@{
  exe = "artifacts/$appSlug/$version/win-x64/$exeName"; app = $appId; environment = 'production'; distribution = 'direct'
  endpoint = 'a loopback test endpoint on this runner; its address and key are not recorded'
}
$report['cleanup'] = $cleanup
$report['canaryCount'] = $canaries.Count
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $Out 'outbound-release-candidate.json') -Encoding utf8
Write-Host "Release-candidate outbound check: $result. Requests: $($received.Count). Batches: $batches. Events: $($eventNames.Count)."
Write-Host ('Event names (count): ' + (@($eventNames | Group-Object | ForEach-Object { "$($_.Name) $($_.Count)" }) -join ', ') + '. Install ids: ' + $installIds.Count + '.')
Write-Host "App sockets: $($report['appSockets']); to the test endpoint: $($report['appSocketsToTestEndpoint'])."
Write-Host "Watcher: $($report['watcherPolls']) polls, mean poll interval $($report['watcherMeanPollMs']) ms."
foreach ($problem in $problems) { Write-Host "  problem: $problem" }
if ($result -ne 'passed') { exit 1 }
