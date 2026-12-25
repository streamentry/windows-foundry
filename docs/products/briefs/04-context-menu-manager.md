# 4. Explorer Doctor

State: per-file right-click timing of each add-on by itself implemented, without turning add-ons off (the Store refused that permission); seeded test 7/7 found, 0 false alarms (apps/context-menu-manager/PRODUCT.md, 2026-12-25). ShellExView compared on features; no timed user tasks. Reviewed 2026-12-12. Original product identity: context-menu-manager.

## Target customer
IT support and users with slow right-click menus

## Verified baseline
Windows 11 uses packaged IExplorerCommand extensions; modern and legacy entries differ. A current Nilesoft issue reports an OS-update regression; one issue does not prove prevalence.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/integrate-packaged-app-with-file-explorer
- https://github.com/moudey/Shell/issues/858

## Job and proposed advantage
Diagnose a reproducible Explorer right-click slowdown with reversible evidence, not generic menu styling.

## Complete minimum workflow
Inventory publisher, entry type and scope; guide user through timed before/after comparisons and individual supported legacy disable/restore; do not execute handler DLLs directly or alter unsupported modern entries. Export redacted support report.

## Comparative benchmark and release gate
20 seeded legacy/packaged entries and known slow test handler; identify supported owner and show measured improvement or unknown; exact registry value/type restoration in all supported trials. Compare ShellExView/Nilesoft workflow.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: Windows right click menu slow; find context menu extension.

Free diagnostics and recovery; $19.99 support profiles/reports after demand.

## Stop condition
Hold if unsupported shell controls or incumbent diagnosis performs equally well.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
