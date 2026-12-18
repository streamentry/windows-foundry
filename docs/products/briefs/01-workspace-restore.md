# 1. Project Recovery

State: prototype. Measured 2026-12-17 against tuned PowerToys Workspaces 0.102.3290.0 on a synthetic 12-resource project: 100 % ready in both, recovery 70-78 % faster, 0 vs 2 duplicates, missing folder reported. Layout, links and missing monitor not covered. Reviewed 2026-12-12. Original product identity: workspace-restore.

## Target customer
Consultants and developers interrupted by reboot/dock changes

## Verified baseline
PowerToys already captures layouts, supports launch arguments and reports launch status; behavior depends on the target app.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://learn.microsoft.com/en-us/windows/powertoys/workspaces

## Job and proposed advantage
Recover a specific project using verified resource identities, not merely window rectangles.

## Complete minimum workflow
Save supported VS Code workspace/folders, browser URL list and next task; preview missing files/changed paths; reconcile existing windows; resume, verify each resource and retry only failed items. Never capture passwords, unsaved content or entire browser profiles.

## Comparative benchmark and release gate
12 seeded resources including a renamed directory, already-open editor and unplugged monitor; compare with a tuned Workspaces configuration. Measure usable project readiness, duplicate windows and explicit unresolved items. Gate: >=90% supported resources ready and 30% less recovery time, zero forced closes.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: restore Windows workspace after restart; reopen VS Code project tabs.

Free: complete one recovery workflow. Pro hypothesis $19.99: versioned checkpoints and multiple project templates.

## Stop condition
Defer if PowerToys plus app-native session restore matches recovery on real tasks.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
