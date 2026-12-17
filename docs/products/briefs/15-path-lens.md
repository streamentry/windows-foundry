# 15. Command Doctor

State: resolver prototype (not in the UI). 2026-12-17: 33/33 seeded cmd/PowerShell 5.1 cases correct with 0 confidently wrong, against real-shell ground truth; where/Get-Command in the open terminal 26/33. No timed user comparison; PowerShell 7 untested. Reviewed 2026-12-12. Original product identity: path-lens.

## Target customer
Developers debugging wrong Python, Node or Git

## Verified baseline
PowerToys already edits/deduplicates PATH and supports profiles. PowerShell Get-Command -All already reveals precedence across aliases/functions/cmdlets/executables.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://learn.microsoft.com/en-us/windows/powertoys/environment-variables
- https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.core/about/about_command_precedence?view=powershell-7.5

## Job and proposed advantage
Explain and fix a concrete command-resolution problem, not just edit environment variables.

## Complete minimum workflow
Choose observed shell context; read process/user/system PATH, PATHEXT and ordered executable candidates; support a user-pasted trusted Get-Command -All report for existing PowerShell sessions; distinguish predicted vs observed, identify stale process environment and propose reversible user-scope diff. Never execute candidate binaries or arbitrary user input.

## Comparative benchmark and release gate
30 seeded cases across cmd/PowerShell: duplicates, stale session, aliases, app execution alias, quoted path, PATHEXT; >=95% correct supported first-match diagnosis or explicit unknown, no false confident result; compare PowerToys plus native commands.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: wrong python version Windows PATH; why node command resolves wrong; Get-Command visualizer.

Free diagnose, safe edit/undo and report; $14.99 project-specific reproducible environment snapshots.

## Stop condition
Stop paid scope if developers solve equally quickly with shell tools.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
