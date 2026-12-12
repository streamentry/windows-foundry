# 19. Quiet Theme (hold)

State: research hypothesis, not implemented or benchmarked. Reviewed 2026-12-12. Original product identity: theme-schedule.

## Target customer
Presenters and accessibility-sensitive users

## Verified baseline
PowerToys Light Switch supports fixed/sun schedules and manual override; Auto Dark Mode already postpones changes for specified processes and games.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://learn.microsoft.com/en-us/windows/powertoys/light-switch
- https://github.com/AutoDarkMode/Windows-Auto-Night-Mode/blob/master/.github/README.md

## Job and proposed advantage
Only plausible narrow job: user-authorized presentation theme consistency with explicit session start/end and accessible restoration.

## Complete minimum workflow
Do not implement generic scheduler. Prototype a manual presentation guard that snapshots supported theme state, checks contrast preference and restores on user-confirmed end; no overriding high contrast or corporate policy.

## Comparative benchmark and release gate
Compare 30 protected-session transitions vs Auto Dark Mode configured process postponement; zero protected transitions, exact supported restoration; require clear observed advantage before build.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: prevent Windows theme changing during presentation.

Free or contribute upstream; no commercial assumption.

## Stop condition
HOLD until five presenters show unresolved pain.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
