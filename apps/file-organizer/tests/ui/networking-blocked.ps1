<#
Release checklist item 3.1 (docs/releases/file-organizer.md): networking blocked before launch.

Adds a Windows Firewall rule that blocks outbound connections of the app's own executable before its first launch. Then
the core invoice task runs through the app's window in four launches, with the rule in place for all of them:
  1. Launch; read the invoices (Invoices), confirm every one, file them (Filed\YYYY-MM), save the handoff and the
     reconciliation CSV files; close the window.
  2. Relaunch; Undo batches undoes the invoice filing; close.
  3. Relaunch; Scan, Move, then Undo batches; close.
  4. Relaunch; Undo batches has nothing left to restore; wait 10 s idle; close.
After step 4 every file is back at its original path with its original SHA-256, both CSV files exist, and the handoff CSV
names every invoice's supplier. The rule is removed afterwards and the removal is checked.

Positive control, first: the same firewall mechanism must stop a separate program. curl.exe must reach https://github.com,
must fail while a block rule for its path exists, and must reach it again once that rule is removed. If not, the run fails
instead of reporting that the app worked offline. With -StandardUser the control request is made by the standard account
(inside its worker when -AppUserModelId is given).

-StandardUser (item 3.1, standard user under the block): the four launches run as a temporary local account that is not an
administrator. The account is created for this run with a random password that is kept in memory and never printed. Every
launch is checked to belong to that account, and the app writes to that account's own %LOCALAPPDATA% and TEMP. The account,
its profile and what it was given are removed afterwards; the sandbox is kept when the run fails. Two forms:
  - published exe (no -AppUserModelId): the exe is copied to a folder that account can run from, and the sandbox is one it
    can modify. The account's profile does not exist before the first launch, which creates it (a cold start).
  - installed package (-AppUserModelId): the package installed for the administrator is registered for the account from its
    installed folder, dependencies first, before the first launch. Every launch is activated in the account's own logon
    session through a worker process that stays logged on for the whole run, so the app has its package identity. The
    worker's logon creates the profile, so the first launch is not a cold start (runAs.profileAfterWorkerStart shows it).
    The registration is removed afterwards; a framework that stays in use is recorded in runAs.keptForAccount.

Limits (state them with any result): the rule blocks outbound connections of this executable only; this drive does not
watch sockets (outbound-traffic.ps1 does, on an unpackaged exe); it runs on one x64 GitHub runner, and the installed-package
mode uses a test-flavor package signed by a temporary certificate; the installed-package standard-user mode is not a cold
start of the profile; the unreachable-update-endpoint variant, the signed package, ARM64 and a real OneDrive folder are not
covered.

Needs an elevated session, because it adds firewall rules and, with -StandardUser, creates the account. The exe is the app of
an installed MSIX package when -AppUserModelId is given (tools/msix-smoke.ps1 passes it), or the published exe otherwise.

Usage: powershell -File networking-blocked.ps1 -Exe <FileOrganizer.App.exe> [-AppUserModelId <PackageFamilyName>!App] [-StandardUser] [-Invoices 6] [-Out <folder>]
Exit code 0 means every check passed; the summary is written to <Out>\networking-blocked.json, or to
<Out>\networking-blocked-standard-user.json with -StandardUser, so the two modes can share one output folder (a smoke run
with both drives overwrote one summary with the other before this).
#>
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$AppUserModelId = '',
  [int]$Invoices = 6,
  [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'invoice-networking-blocked-ui'),
  [switch]$StandardUser
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
Import-Module (Join-Path $repo 'tools\uitest\FoundryUi.psm1') -Force
Import-Module (Join-Path $repo 'tools\uitest\FoundryAccount.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'InvoiceJournal.psm1') -Force
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Exe = (Resolve-Path $Exe).Path

$tag = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$sha = [Security.Cryptography.SHA256]::Create()
$log = [Collections.Generic.List[object]]::new()
$firewall = [ordered]@{}
$runAs = [ordered]@{ standardUser = [bool]$StandardUser }
$expected = @{}
$suppliers = [ordered]@{}
$journalRoots = @()
$journalName = ''
$sandbox = ''
$inbox = ''
$credential = $null
$account = $null
$standardName = ''
$userProfile = ''
$userLocalAppData = ''
$programDataRoot = ''
$appDir = ''
$session = $null
$registration = $null
$result = 'failed'
$failure = $null
$app = $null
$appRule = $null
$controlRule = $null

function Get-Hash([string]$path) { [BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($path))) }

function Write-Step([string]$step, $data = @{}) {
  $entry = [ordered]@{ step = $step; at = (Get-Date).ToString('o') }
  foreach ($k in $data.Keys) { $entry[$k] = $data[$k] }
  $log.Add($entry)
  Write-Host ("{0}: {1}" -f $step, (($data.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join ', '))
}

function Get-Files([string]$filter) { @(Get-ChildItem -LiteralPath $inbox -Recurse -File -Filter $filter) }

function Get-Journal { Find-InvoiceJournal -Roots $journalRoots -Name $journalName }

function Wait-Until([scriptblock]$condition, [string]$what, [int]$timeoutMs = 60000) {
  $clock = [Diagnostics.Stopwatch]::StartNew()
  while (-not (& $condition)) {
    if ($clock.ElapsedMilliseconds -gt $timeoutMs) { throw "Timed out waiting for $what" }
    Start-Sleep -Milliseconds 50
  }
}

function Confirm-Dialog($app) { Invoke-FoundryButton $app 'PrimaryButton' }

function Open-App {
  if ($StandardUser -and $AppUserModelId) {
    # The installed app is activated in the account's own logon session (its worker), so it has that account's package identity.
    $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId -TimeoutSeconds 120 -Activate {
      $runAs['activation'] = Invoke-FoundryPackageActivation -AppUserModelId $AppUserModelId -Exe $Exe -Session $session
    }
    $processUser = Get-FoundryProcessUser -ProcessId $app.Process.Id
    $runAs['processUser'] = $processUser
    if ($processUser -ne $standardName) { Stop-FoundryApp $app; throw "The app runs as '$processUser', not as $standardName" }
  } elseif ($StandardUser) {
    # The temporary account's own profile folders, so the app writes there and not into the runner's.
    $userTemp = Join-Path $userLocalAppData 'Temp'
    $userRoaming = Join-Path $userProfile 'AppData\Roaming'
    $environment = @{ USERPROFILE = $userProfile; LOCALAPPDATA = $userLocalAppData; APPDATA = $userRoaming; TEMP = $userTemp; TMP = $userTemp }
    $app = Start-FoundryApp -Exe $Exe -Credential $credential -WorkingDirectory $appDir -Environment $environment -TimeoutSeconds 120
    $processUser = Get-FoundryProcessUser -ProcessId $app.Process.Id
    $runAs['processUser'] = $processUser
    if ($processUser -ne $standardName) { Stop-FoundryApp $app; throw "The app runs as '$processUser', not as $standardName" }
  } else {
    $app = Start-FoundryApp -Exe $Exe -AppUserModelId $AppUserModelId
  }
  Maximize-FoundryWindow $app
  Set-FoundryValue $app 'Folder' $inbox
  $app
}

function Test-Placement {
  <# Every synthetic file back at its original path with its original content, and no file other than the CSV exports. #>
  foreach ($name in $expected.Keys) {
    $path = Join-Path $inbox $name
    if (-not [IO.File]::Exists($path)) { throw "$name is not back at $path" }
    if ((Get-Hash $path) -ne $expected[$name]) { throw "$name changed content" }
  }
  $extra = @(Get-ChildItem -LiteralPath $inbox -Recurse -File | Where-Object { -not $expected.ContainsKey($_.Name) -and $_.Extension -ne '.csv' })
  if ($extra.Count) { throw "Unexpected files in the inbox: $($extra.FullName -join ', ')" }
}

function Invoke-Curl([int]$maxSeconds) {
  <# Exit code of one HTTPS request to github.com made by curl.exe; 0 means it was reached. In standard-user mode the
     request is made by the temporary account: inside its worker when the installed package is driven (the worker keeps the
     account's logon session open), otherwise by Start-Process -Credential. Writes nothing to the pipeline. #>
  $curlArgs = @('--silent', '--output', 'NUL', '--max-time', [string]$maxSeconds, 'https://github.com/')
  if ($session) {
    $answerPath = Join-Path $session.Sandbox.Results ('curl-' + [Guid]::NewGuid().ToString('N').Substring(0, 8) + '.json')
    $jobText = @'
$ErrorActionPreference = 'Continue'
& '__CURL__' --silent --output NUL --max-time __SECONDS__ https://github.com/
[pscustomobject]@{ exitCode = $LASTEXITCODE; user = $env:USERNAME } | ConvertTo-Json | Set-Content -LiteralPath '__RESULT__' -Encoding utf8
'@
    $jobText = $jobText.Replace('__CURL__', $script:Curl).Replace('__SECONDS__', [string]$maxSeconds).Replace('__RESULT__', $answerPath)
    $job = Invoke-FoundryAccountJob -Session $session -Name 'curl' -Text $jobText -TimeoutSeconds ($maxSeconds + 120)
    if (-not $job.ok) { throw "The control request as $standardName failed: $($job.error)" }
    return (Get-Content -Raw -LiteralPath $answerPath | ConvertFrom-Json).exitCode
  }
  if ($credential) {
    return (Start-Process -FilePath $script:Curl -ArgumentList $curlArgs -Credential $credential -WorkingDirectory $appDir -WindowStyle Hidden -Wait -PassThru).ExitCode
  }
  & $script:Curl @curlArgs
  $LASTEXITCODE
}

try {
  Assert-FoundryElevated -Reason 'This drive adds Windows Firewall rules, so it'

  if ($StandardUser) {
    # A temporary local account that is not an administrator. The password is random, kept in memory only, and never printed.
    $account = New-FoundryStandardAccount -Tag $tag
    $standardName = $account.Name
    $credential = $account.Credential
    $userProfile = $account.Profile
    $userLocalAppData = $account.LocalAppData
    $runAs['account'] = $standardName
    if ($AppUserModelId) {
      # The installed app runs from its own folder, which the account can read, so only the sandbox is made. The worker keeps
      # the account's logon session open for the whole run, and its logon creates the account's profile.
      $runAs['profileBeforeWorkerStart'] = [bool](Test-Path -LiteralPath $userProfile)
      $workspace = New-FoundryAccountSandbox -Tag $tag -Account $standardName -Prefix 'FoundryNetworking'
      $programDataRoot = $workspace.Root
      $sandbox = $workspace.Work
      $session = Start-FoundryAccountSession -Account $account -Sandbox $workspace
      $runAs['profileAfterWorkerStart'] = [bool](Test-Path -LiteralPath $userProfile)
    } else {
      $runAs['profileBeforeFirstLaunch'] = [bool](Test-Path -LiteralPath $userProfile)
      # The app copy and the sandbox live in ProgramData: the account reads the copy and modifies the sandbox.
      $workspace = New-FoundryAccountWorkspace -Exe $Exe -Tag $tag -Account $standardName -Prefix 'FoundryNetworking'
      $programDataRoot = $workspace.Root
      $appDir = $workspace.AppDir
      $Exe = $workspace.Exe
      $runAs['exeCopy'] = $Exe
      $sandbox = $workspace.Work
    }
  } else {
    # Not under %TEMP% or %LOCALAPPDATA%: writes there by an MSIX-installed app are redirected into its package.
    $sandbox = Join-Path $env:USERPROFILE "invoice-networking-$tag"
  }
  $inbox = Join-Path $sandbox 'inbox'
  New-Item -ItemType Directory -Force -Path $inbox | Out-Null
  $inbox = (Get-Item $inbox).FullName

  # Synthetic invoices with every field labeled (so each one can be confirmed as pre-filled), plus plain notes for the move.
  for ($i = 1; $i -le $Invoices; $i++) {
    $name = 'invoice-{0:D3}.txt' -f $i
    $supplier = "Networking Check Supplier $i"
    [IO.File]::WriteAllText((Join-Path $inbox $name), "Supplier: $supplier`nInvoice ID: NC-$i`nDate: 2026-11-$('{0:D2}' -f $i)`nCurrency: EUR`nTotal: $($i * 10).25`n")
    $suppliers[$name] = $supplier
  }
  for ($i = 1; $i -le 20; $i++) { [IO.File]::WriteAllText((Join-Path $inbox ('note-{0:D3}.md' -f $i)), "Synthetic note $i`n$([Guid]::NewGuid())") }
  foreach ($f in Get-ChildItem -LiteralPath $inbox -File) { $expected[$f.Name] = Get-Hash $f.FullName }

  $journalRoots = @(Get-InvoiceJournalRoots -AppUserModelId $AppUserModelId -UserLocalAppData $userLocalAppData)
  $journalName = Get-InvoiceJournalName -Inbox $inbox
  if (Get-Journal) { throw 'A journal already exists for the temporary inbox' }

  # 0. Positive control: a block rule must stop a separate program's connections, and stop doing so only while it exists.
  # System32's copy, by full path: the runner's PATH also finds Git's curl.exe, and two matches break the control.
  $script:Curl = Join-Path $env:SystemRoot 'System32\curl.exe'
  if (-not (Test-Path -LiteralPath $script:Curl)) { throw "The control needs $($script:Curl)" }
  $baseline = Invoke-Curl 30
  if ($baseline -ne 0) { throw "Control baseline: curl.exe could not reach https://github.com (exit $baseline), so the control cannot run" }
  $controlRule = New-NetFirewallRule -DisplayName "Foundry networking control $tag" -Direction Outbound -Program $script:Curl -Action Block -Profile Any
  $blocked = Invoke-Curl 15
  if ($blocked -eq 0) { throw 'Control failed: curl.exe reached https://github.com while a block rule for its path existed' }
  Remove-NetFirewallRule -Name $controlRule.Name
  $controlRule = $null
  $restored = Invoke-Curl 30
  if ($restored -ne 0) { throw "Control failed: curl.exe could not reach https://github.com after its rule was removed (exit $restored)" }
  $firewall['controlBaselineExit'] = $baseline
  $firewall['controlBlockedExit'] = $blocked
  $firewall['controlRestoredExit'] = $restored
  Write-Step 'control' @{ baselineExit = $baseline; blockedExit = $blocked; restoredExit = $restored; asStandardUser = [bool]$StandardUser }

  # 1. Block the app's own outbound connections before its first launch.
  $appRule = New-NetFirewallRule -DisplayName "Foundry networking gate $tag (file-organizer)" -Direction Outbound -Program $Exe -Action Block -Profile Any
  $programs = @(Get-NetFirewallRule -Name $appRule.Name | Get-NetFirewallApplicationFilter | ForEach-Object { $_.Program })
  if ($programs.Count -ne 1 -or -not [string]::Equals($programs[0], $Exe, [StringComparison]::OrdinalIgnoreCase)) {
    throw "The block rule does not name the app's executable: $($programs -join ', ')"
  }
  $firewall['appRuleProgram'] = $programs[0]
  Write-Step 'app-blocked' @{ exe = $Exe }

  if ($session) {
    # The installed package is registered for the account before its first launch: its dependencies first, then the app.
    $registration = Register-FoundryPackageForAccount -AppUserModelId $AppUserModelId -Session $session
    $runAs['registeredForAccount'] = $registration.Registered
    if (-not $registration.Ok) { throw "Registering the package for $standardName failed: $($registration.Error)" }
    Write-Step 'registered-for-account' @{ packages = @($registration.Registered).Count }
  }

  # 2. Launch 1: read, confirm and file the invoices, then save both CSV files.
  $app = Open-App
  Write-Step 'launched' @{ startupMs = $app.StartupMs; processUser = $runAs['processUser'] }
  Invoke-FoundryButton $app 'Invoices'
  Wait-FoundryEnabled $app 'Invoices'
  for ($i = 0; $i -lt $Invoices; $i++) {
    Wait-FoundryEnabled $app 'ConfirmButton' 10000
    Invoke-FoundryButton $app 'ConfirmButton'
  }
  Wait-FoundryEnabled $app 'FileInvoices'
  Write-Step 'invoices-confirmed' @{ status = (Get-FoundryValue $app 'Status') }
  Invoke-FoundryButton $app 'FileInvoices'
  Confirm-Dialog $app
  Wait-Until { (Get-Files '*.txt' | Where-Object { $_.DirectoryName -ne $inbox }).Count -eq $Invoices } 'every invoice to be filed'
  Wait-FoundryEnabled $app 'Handoff'
  Write-Step 'invoices-filed' @{ filed = (Get-Files '*.txt' | Where-Object { $_.DirectoryName -ne $inbox }).Count }
  Invoke-FoundryButton $app 'Handoff'
  Confirm-Dialog $app
  Wait-Until { (Get-Files 'invoice-handoff-*.csv').Count -eq 1 } 'the handoff CSV'
  Wait-FoundryEnabled $app 'Export'
  Invoke-FoundryButton $app 'Export'
  Confirm-Dialog $app
  Wait-Until { (Get-Files 'invoice-reconciliation-*.csv').Count -eq 1 } 'the reconciliation CSV'
  Wait-FoundryEnabled $app 'Recovery'
  Write-Step 'csv-saved'
  Close-FoundryApp $app
  # The move journal that lets the filing be undone must be in this run's own %LOCALAPPDATA% and must survive the close.
  $journalAfterFiling = Get-Journal
  if (-not $journalAfterFiling) { throw 'No move journal after filing, so Undo batches could not undo it' }
  $runAs['journalAfterFiling'] = $journalAfterFiling
  if ($StandardUser -and $AppUserModelId) {
    # Recorded, not asserted: it shows whether the installed app kept its journal in the package's LocalCache.
    $packageLocalCache = Join-Path $userLocalAppData ('Packages\' + $AppUserModelId.Split('!')[0] + '\LocalCache')
    $runAs['journalInPackageLocalCache'] = $journalAfterFiling.StartsWith($packageLocalCache, [StringComparison]::OrdinalIgnoreCase)
  }
  Write-Step 'journal-kept' @{ path = $journalAfterFiling }

  # 3. Launch 2: undo the invoice filing.
  $app = Open-App
  Invoke-FoundryButton $app 'Recovery'
  Confirm-Dialog $app
  Wait-Until { (Get-Files 'invoice-*.txt' | Where-Object { $_.DirectoryName -eq $inbox }).Count -eq $Invoices } 'the invoice filing to be undone'
  Wait-FoundryEnabled $app 'Recovery'
  Write-Step 'filing-undone'
  Close-FoundryApp $app

  # 4. Launch 3: preview and move every file, then undo the move.
  $app = Open-App
  Invoke-FoundryButton $app 'Scan'
  Wait-FoundryEnabled $app 'Move'
  Invoke-FoundryButton $app 'Move'
  Confirm-Dialog $app
  Wait-Until { -not (Get-Files '*' | Where-Object { $_.DirectoryName -eq $inbox -and $_.Extension -ne '.csv' }) } 'every file to move'
  Wait-FoundryEnabled $app 'Recovery'
  Write-Step 'moved'
  Invoke-FoundryButton $app 'Recovery'
  Confirm-Dialog $app
  Wait-Until { (Get-Files '*' | Where-Object { $_.DirectoryName -eq $inbox -and $_.Extension -ne '.csv' }).Count -eq $expected.Count } 'the move to be undone'
  Wait-FoundryEnabled $app 'Recovery'
  Write-Step 'move-undone'
  Close-FoundryApp $app

  # 5. Launch 4: nothing left to restore; stay idle so delayed work has time to run.
  $app = Open-App
  Invoke-FoundryButton $app 'Recovery'
  Wait-FoundryEnabled $app 'Recovery'
  $numbers = @([regex]::Matches((Get-FoundryValue $app 'Status'), '\d+') | ForEach-Object { [int]$_.Value })
  if ($numbers.Count -lt 1 -or $numbers[0] -ne 0) { throw "Expected nothing left to restore; status: $(Get-FoundryValue $app 'Status')" }
  Start-Sleep -Seconds 10
  Write-Step 'idle-after-recovery'
  Close-FoundryApp $app
  $app = $null

  # 6. Every file is back, and both CSV files exist and name every supplier.
  Test-Placement
  $handoff = @(Get-Files 'invoice-handoff-*.csv')
  $reconciliation = @(Get-Files 'invoice-reconciliation-*.csv')
  if ($handoff.Count -ne 1 -or $reconciliation.Count -ne 1) { throw "Expected one handoff and one reconciliation CSV; found $($handoff.Count) and $($reconciliation.Count)" }
  $csv = Get-Content -LiteralPath $handoff[0].FullName -Raw
  foreach ($supplier in $suppliers.Values) {
    if (-not $csv.Contains($supplier)) { throw "The handoff CSV does not name $supplier" }
  }
  $firewall['suppliersInHandoff'] = $suppliers.Count
  Write-Step 'verified' @{ invoices = $Invoices; suppliersInHandoff = $suppliers.Count }
  $result = 'passed'
} catch {
  $failure = $_.Exception.Message
  Write-Host "FAILED: $failure"
} finally {
  if ($app) { Stop-FoundryApp $app }
  $rules = @($appRule, $controlRule) | Where-Object { $_ }
  foreach ($rule in $rules) { Remove-NetFirewallRule -Name $rule.Name -ErrorAction SilentlyContinue }
  $left = @($rules | ForEach-Object { Get-NetFirewallRule -Name $_.Name -ErrorAction SilentlyContinue } | Where-Object { $_ })
  $firewall['rulesRemoved'] = ($left.Count -eq 0)
  if ($left.Count) {
    $result = 'failed'
    $failure = @($failure, "Firewall rule still present after the run: $($left.DisplayName -join ', ')" | Where-Object { $_ }) -join '; '
  }
  if ($registration) {
    # The package leaves the account before the account is removed, while its worker still holds the logon session (see
    # outbound-traffic.ps1). A failure here fails the run: the runner would keep a registration for a removed account.
    try {
      $unregistered = Unregister-FoundryPackageForAccount -Registration $registration -Session $session
      $runAs['removedForAccount'] = $unregistered.Removed
      $runAs['keptForAccount'] = $unregistered.Kept
      if (-not $unregistered.Ok) { throw $unregistered.Error }
    } catch {
      $result = 'failed'
      $failure = @($failure, "Removing the package from the account failed: $_" | Where-Object { $_ }) -join '; '
    }
  }
  if ($session) {
    try { Stop-FoundryAccountSession -Session $session } catch {
      $result = 'failed'
      $failure = @($failure, "Stopping the account's worker failed: $_" | Where-Object { $_ }) -join '; '
    }
  }
  if ($account) {
    $removed = Remove-FoundryStandardAccount -Account $account
    $runAs['accountRemoved'] = $removed.accountRemoved
    $runAs['profileRemoved'] = $removed.profileRemoved
  }
  $summary = [ordered]@{
    result = $result; failure = $failure; exe = $Exe; appUserModelId = $AppUserModelId; invoices = $Invoices
    runAs = $runAs; firewall = $firewall
    journal = $(if ($journalRoots.Count -and $journalName) { Get-Journal } else { $null })
    os = [Environment]::OSVersion.VersionString; arch = $env:PROCESSOR_ARCHITECTURE; ranAt = (Get-Date).ToString('o'); steps = $log
  }
  $summaryName = $(if ($StandardUser) { 'networking-blocked-standard-user.json' } else { 'networking-blocked.json' })
  $summary | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 (Join-Path $Out $summaryName)
  if ($result -eq 'passed') {
    foreach ($root in $journalRoots) { Remove-Item -LiteralPath (Join-Path $root $journalName) -Recurse -Force -ErrorAction SilentlyContinue }
    if ($programDataRoot) { Remove-Item -LiteralPath $programDataRoot -Recurse -Force -ErrorAction SilentlyContinue }
    if (-not $StandardUser -and $sandbox) { Remove-Item -LiteralPath $sandbox -Recurse -Force -ErrorAction SilentlyContinue }
  } else {
    Write-Host "Kept for inspection: $sandbox (journal folder $journalName)"
  }
}
if ($result -ne 'passed') { exit 1 }
