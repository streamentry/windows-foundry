# UI test tools

Shared PowerShell for driving Windows Foundry apps through UI Automation. Use it instead of copying helpers into each app's drive script.

## Module: `FoundryUi.psm1`

| Function | Purpose |
| --- | --- |
| `Start-FoundryApp -Exe <path> [-AppUserModelId <PackageFamilyName>!App] [-Credential <pscredential> -WorkingDirectory <folder>]` | Start the app, wait for its window, return `{ Process, Window, StartupMs }`. With `-AppUserModelId`, an installed MSIX app is started through its activation, so it runs with its package identity. With `-Credential`, the app runs as that local user; it inherits the caller's environment, so pass that user's TEMP and LOCALAPPDATA in `-Environment` |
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
