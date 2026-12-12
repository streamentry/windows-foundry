# 9. Project Handoff (track of #1)

State: research hypothesis, not implemented or benchmarked. Reviewed 2026-12-12. Original product identity: workspace-restore.

## Target customer
Developers switching between client projects

## Verified baseline
PowerToys can reopen configured URLs/files and move existing windows, but restoration varies by app; do not claim universal session capture.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://learn.microsoft.com/en-us/windows/powertoys/workspaces

## Job and proposed advantage
Resume a project with a clear next action and verified resources without disturbing other work.

## Complete minimum workflow
Explicit checkpoint note; distinguish saved resource, open resource and missing resource; switch without closing anything by default; local links and workspace-specific browser URL lists; user-controlled exclusions.

## Comparative benchmark and release gate
10 switches across 3 projects with unsaved unrelated documents; zero forced closures, correct notes and resource associations, 30% lower task-resumption time vs tuned Workspaces plus notes.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: switch between work projects Windows; resume coding project.

Included in Project Recovery; project templates may be paid.

## Stop condition
No separate SKU; kill if native notes+workspace workflow matches.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
