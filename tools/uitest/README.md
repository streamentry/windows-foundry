# UI test tools

Shared PowerShell for driving Windows Foundry apps through UI Automation. Use it instead of copying helpers into each app's drive script.

## Module: `FoundryUi.psm1`

| Function | Purpose |
| --- | --- |
| `Start-FoundryApp -Exe <path> [-AppUserModelId <PackageFamilyName>!App] [-Credential <pscredential> -WorkingDirectory <folder>]` | Start the app, wait for its window, return `{ Process, Window, StartupMs }`. With `-AppUserModelId`, an installed MSIX app is started through its activation, so it runs with its package identity. With `-AppUserModelId` and `-Credential`, that activation runs in the user's own logon session (the package must be registered for that user, and `-WorkingDirectory` must be readable by that user). With `-Credential` alone, the app runs as that local user; it inherits the caller's environment, so pass that user's TEMP and LOCALAPPDATA in `-Environment` |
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

For drives that must run an app as an ordinary user: `apps/file-organizer/tests/ui/networking-blocked.ps1 -StandardUser`, `outbound-traffic.ps1 -StandardUser` (published exe, or with `-AppUserModelId` the installed package) and `outbound-traffic-installed-standard-user.ps1`. Every function except `Get-FoundryProcessUser` needs an elevated session. Run it on PowerShell 7 (`pwsh`): creating the password uses `RandomNumberGenerator.GetInt32`, which Windows PowerShell 5.1 does not have.

| Function | Purpose |
| --- | --- |
| `Assert-FoundryElevated [-Reason <text>]` | Throws unless the session is an administrator |
| `New-FoundryStandardAccount -Tag <8 lowercase hex>` | Creates `FoStd<Tag>`, which is not an administrator, with a random password that is kept in memory and never printed. Returns `Name`, `Credential`, `Profile` and `LocalAppData`; the profile folder appears at the account's first logon |
| `New-FoundryAccountWorkspace -Exe <path> -Tag <tag> -Account <name> [-Prefix <text>]` | Makes `%ProgramData%\<Prefix>-<Tag>` with `app`, a copy of the exe's folder that the account can read, and `work`, which it can modify. Returns `Root`, `AppDir`, `Exe` (the copy) and `Work` |
| `New-FoundryAccountSandbox -Tag <tag> -Account <name> [-Prefix <text>]` | Makes `%ProgramData%\<Prefix>-<Tag>` with `work` (the account can modify), `results` (it can modify; each command's result is written here) and `control` (it can read; the administrator's plans go here). Nothing is copied, for a package installed for the administrator. Returns `Root`, `Work`, `Results` and `Control` |
| `Invoke-FoundryAccountScript -Account <object> -Name <text> -Text <script> -Sandbox <object> [-TimeoutSeconds 600]` | Saves the script as `<Sandbox.Control>\<Name>.ps1` and runs it with `-File` as the account, in its own logon session; returns the exit code |
| `Register-FoundryPackageForAccount -AppUserModelId <PackageFamilyName>!App -Account <object> -Sandbox <object>` | Registers the administrator's installed package and its dependencies, dependencies first, for the account from their installed folders (`Add-AppxPackage -DisableDevelopmentMode -Register`). Returns `Ok`, `Registered` (the full names this call registered) and `Error`; packages the account already had are left alone |
| `Unregister-FoundryPackageForAccount -Registration <object> -Account <object> -Sandbox <object>` | Removes, for the account, what `Register-FoundryPackageForAccount` registered, the app first. Returns `Ok`, `Removed` and `Error` |
| `Grant-FoundryAccountFolder -Path <folder> -Account <name> -Access Read\|Modify` | Grants the rights on a folder and everything under it (`icacls`) |
| `Get-FoundryProcessUser -ProcessId <id>` | The account name that owns a process |
| `Remove-FoundryStandardAccount -Account <object>` | Removes the account and its profile folder; returns `accountRemoved` and `profileRemoved` |

To start the app as that account, pass `-Credential` and `-WorkingDirectory` to `Start-FoundryApp`. With `-AppUserModelId` too, the activation runs in the account's own logon session, so the app has that account's package identity; the package must be registered for the account first.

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
