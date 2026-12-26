# UI test tools

Shared PowerShell for driving Windows Foundry apps through UI Automation. Use it instead of copying helpers into each app's drive script.

## Module: `FoundryUi.psm1`

| Function | Purpose |
| --- | --- |
| `Start-FoundryApp -Exe <path> [-AppUserModelId <PackageFamilyName>!App] [-Credential <pscredential> -WorkingDirectory <folder>] [-Activate <scriptblock>]` | Start the app, wait for its window, return `{ Process, Window, StartupMs }`. With `-AppUserModelId`, an installed MSIX app is started through its activation, so it runs with its package identity. With `-AppUserModelId` and `-Activate <scriptblock>`, the scriptblock performs the activation instead of the shell call (for example in a standard account's worker session, see `FoundryAccount.psm1`); the process and window are still found here. With `-Credential` alone, the app runs as that local user; it inherits the caller's environment, so pass that user's TEMP and LOCALAPPDATA in `-Environment` |
| `Maximize-FoundryWindow $app` | Maximize the window. On GitHub's runner a new window is 754 px wide, where the command bar moves commands into its overflow menu |
| `Find-FoundryElement $app <AutomationId>` | Wait for a control by AutomationId (`-ByName` for Name) |
| `Set-FoundryValue` / `Get-FoundryValue` | Value pattern set and get (falls back to Name) |
| `Invoke-FoundryButton` | Invoke pattern |
| `Wait-FoundryText $app <id> <regex>` | Wait until a status or output matches (`-Not` to wait until it stops) |
| `Get-FoundryAccessibilityIssues $app` | Interactive controls with no accessible name |
| `Save-FoundryWindowImage $app <png>` | Window-only screenshot (covering windows excluded) |
| `Set-FoundryAppTheme` / `Restore-FoundryAppTheme` | Switch the per-user light/dark app theme |
| `Stop-FoundryApp $app` | Stop the process |
| `Close-FoundryApp $app` | Close the window as a user does (`CloseMainWindow`) and wait for the process to exit; throws if it stays open |
| `Wait-FoundryEnabled $app <AutomationId>` | Wait until a control is enabled (a command that a batch disables while it runs) |
| `Send-FoundryKey $app Tab [-Shift] [-Ctrl] [-Alt]` / `Send-FoundryText $app <text>` | Real key presses (SendInput) for keyboard-only drives; refuses unless the app's window is in the foreground |
| `Get-FoundryFocus $app` | The focused element (id, name, type, rectangle) and whether focus is still inside the app |

Give every control an `AutomationProperties.AutomationId` and an accessible name; drive scripts and the capture both depend on them.

## Module: `FoundryAccount.psm1`

For drives that must run an app as an ordinary user: `apps/file-organizer/tests/ui/networking-blocked.ps1 -StandardUser` (published exe, or with `-AppUserModelId` the installed package, which `networking-blocked-installed-standard-user.ps1` calls), `outbound-traffic.ps1 -StandardUser` (published exe, or with `-AppUserModelId` the installed package) and `outbound-traffic-installed-standard-user.ps1`. Every function except `Get-FoundryProcessUser` needs an elevated session. Run it on PowerShell 7 (`pwsh`): creating the password uses `RandomNumberGenerator.GetInt32`, which Windows PowerShell 5.1 does not have.

| Function | Purpose |
| --- | --- |
| `Assert-FoundryElevated [-Reason <text>]` | Throws unless the session is an administrator |
| `New-FoundryStandardAccount -Tag <8 lowercase hex>` | Creates `FoStd<Tag>`, which is not an administrator, with a random password that is kept in memory and never printed. Returns `Name`, `Credential`, `Profile` and `LocalAppData`; the profile folder appears at the account's first logon |
| `New-FoundryAccountWorkspace -Exe <path> -Tag <tag> -Account <name> [-Prefix <text>]` | Makes `%ProgramData%\<Prefix>-<Tag>` with `app`, a copy of the exe's folder that the account can read, and `work`, which it can modify. Returns `Root`, `AppDir`, `Exe` (the copy) and `Work` |
| `New-FoundryAccountSandbox -Tag <tag> -Account <name> [-Prefix <text>]` | Makes `%ProgramData%\<Prefix>-<Tag>` with `work`, `results` and `control` (each the account can modify; `control\jobs` holds the jobs). Nothing is copied, for a package installed for the administrator. Returns `Root`, `Work`, `Results` and `Control` |
| `Start-FoundryAccountSession -Account <object> -Sandbox <object>` | Starts a worker process as the account (`-Credential`) that stays logged on until `Stop-FoundryAccountSession`. Returns `Account`, `Sandbox`, `Process` and `Sequence` |
| `Invoke-FoundryAccountJob -Session <object> -Name <text> -Text <script> [-TimeoutSeconds 600]` | Runs a script in the worker, in order, and returns its status `{ ok, error }`. Do not use `exit` in a job: it would end the worker |
| `Stop-FoundryAccountSession -Session <object>` | Asks the worker to finish, waits up to 20 s and stops it if needed |
| `Register-FoundryPackageForAccount -AppUserModelId <PackageFamilyName>!App -Session <object>` | Registers the administrator's installed package and its dependencies, dependencies first, for the account from their installed folders (`Add-AppxPackage -DisableDevelopmentMode -Register`). Returns `Ok`, `Registered` (the full names this call registered) and `Error`; packages the account already had are left alone |
| `Unregister-FoundryPackageForAccount -Registration <object> -Session <object>` | Removes, for the account, what `Register-FoundryPackageForAccount` registered, the app first. Returns `Ok`, `Removed` and `Error` |
| `Invoke-FoundryPackageActivation -AppUserModelId <PackageFamilyName>!App -Session <object>` | Starts the package's app through the shell in the account's worker session; pass it to `Start-FoundryApp -Activate` |
| `Grant-FoundryAccountFolder -Path <folder> -Account <name> -Access Read\|Modify` | Grants the rights on a folder and everything under it (`icacls`) |
| `Get-FoundryProcessUser -ProcessId <id>` | The account name that owns a process |
| `Remove-FoundryStandardAccount -Account <object>` | Removes the account and its profile folder; returns `accountRemoved` and `profileRemoved` |

An installed app is started for a standard account with `Start-FoundryApp -AppUserModelId <pfn>!App -Activate { Invoke-FoundryPackageActivation -AppUserModelId <pfn>!App -Session $session }`, after `Start-FoundryAccountSession` and `Register-FoundryPackageForAccount`. Every step for the account runs as a job in that one worker, which stays logged on: a short `-Credential` process ends its logon session, and removing a package then failed with "a user was logged off" (MSIX run 51638037185). A published exe is started with `Start-FoundryApp -Credential -WorkingDirectory`.

## Module: `FoundryNetwork.psm1` (socket watch)

Records every TCP connection and UDP endpoint owned by the watched processes, by polling the IP Helper owner-PID tables on its own thread (no admin rights). The outbound-traffic drives use it.

| Function | What it does |
| --- | --- |
| `Start-FoundrySocketWatch [-IntervalMs 5]` | Starts the poller (call once per drive) |
| `Watch-FoundryProcess -Id <pid>` | Attributes this process's sockets from now on; watch a process as soon as it starts |
| `Unwatch-FoundryProcess -Id <pid>` | Stops attributing this process's sockets from now on; sockets already recorded are kept |
| `Get-FoundrySockets [-ProcessId <pid>]` | Sockets recorded for one process (0 or none: all). Each has `Protocol`, `Pid`, `Local`, `Remote`, `RemoteAddress` (null for UDP), `State`, `FirstSeen`; `ToString()` gives `TCP pid N local -> remote STATE` |
| `Get-FoundryWatchStats` | Poll count, mean poll interval in ms, and any watcher error |
| `Stop-FoundrySocketWatch` | Stops the poller; throws if it failed, so a failed watch is never reported as "no traffic" |

Limits to state with any result: a connection that opens and closes within one poll can be missed (the mean poll interval is recorded in each summary); only watched processes are attributed; DNS lookups run in the Windows DNS Client service; child processes are not watched. The module does not block the network.

## Module: `FoundryDisplay.psm1` (DPI scale and display mode)

Changes the primary display for the rest of the drive. Use it only on a machine where that is acceptable: GitHub's runner, or your own PC for a short run. Restore the scale and the mode in a `finally` block; `file-organizer`'s `dpi-scale.ps1` does.

| Function | What it does |
| --- | --- |
| `Get-FoundryDpiScale` | The primary display's scale as `Percent`, with its `Recommended` scale and the relative values the API reports (`MinRel`, `CurRel`, `MaxRel`) |
| `Set-FoundryDpiScale -Percent <100 to 500>` | Sets the scale and waits until the API reports it. Returns the previous percentage. Throws when the display's range does not allow it |
| `Get-FoundryDisplayModes` | Every mode the primary display lists, with `Width`, `Height`, `BitsPerPixel` and `Frequency` |
| `Set-FoundryDisplayMode -Width <w> -Height <h>` | Changes the mode for this session only (nothing is written to the registry). Returns an object for `Restore-FoundryDisplayMode` |
| `Restore-FoundryDisplayMode -Change <object>` | Puts back the mode that `Set-FoundryDisplayMode` replaced |

The scale range depends on the mode. On the runner's 1024 x 768 mode Windows offers up to 125%; on 1920 x 1080 up to 175%. The runner lists no mode larger than 1920 x 1080, so 200% is not reachable there. Read `Get-FoundryDpiScale` before you set a scale.

## Module: `TelemetryCapture.psm1` (release-candidate telemetry)

For the release-candidate drives (`outbound-release-candidate.ps1` of an app). `Start-TelemetryCapture` and `Stop-TelemetryCapture` run a loopback HTTPS capture; `New-TelemetryTestCertificate` and `Set-TelemetryTestTrust` trust a test certificate for the current user only while a drive runs; `Open-IngestEnvelope` decrypts the factory wire format with the run's key; `Test-IngestBatch -ExpectedApp <appId> -Canaries <text>` checks the allowlist (lifecycle events, numeric properties, identifier text, no canary text). `Invoke-TelemetrySelfTest` runs the decryptor against `libs/Foundry.Telemetry.Tests/vector.json` and invalid batches on any PC. It runs on GitHub's Windows runner only, because it trusts a certificate.

## Capture: `capture.ps1`

`pwsh tools/uitest/capture.ps1 -Exe <app.exe> -Out <folder> [-Drive <script.ps1>] [-FailOnAccessibility]`

Writes light and dark screenshots, time to first window, an accessibility list, an optional drive-script log, `report.json` and `summary.md`.

## From macOS or Linux (agents without Windows)

```sh
gh workflow run ui-capture.yml --ref <branch> -f slug=<app-slug> [-f drive=apps/<slug>/tests/.../drive.ps1]
gh run watch "$(gh run list --workflow ui-capture.yml --limit 1 --json databaseId --jq '.[0].databaseId')"
gh run download <run-id> -n ui-capture-<app-slug> -D /tmp/ui-<app-slug>
```

Then read `summary.md` and look at the PNGs. Hosted runners are Windows Server 2025 at 100% scale, so this does not replace the DPI, high-contrast and Narrator checks on a real Windows 11 PC.
