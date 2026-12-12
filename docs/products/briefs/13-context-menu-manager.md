# 13. Explorer Support Profiles (track of #4)

State: research hypothesis, not implemented or benchmarked. Reviewed 2026-12-12. Original product identity: context-menu-manager.

## Target customer
Independent IT technicians

## Verified baseline
Modern Explorer commands require app identity and registered IExplorerCommand; legacy verbs use different registration.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/integrate-packaged-app-with-file-explorer
- https://learn.microsoft.com/en-us/windows/win32/shell/creating-static-cascading-menus

## Job and proposed advantage
Repeat a diagnosis across different machines without blindly replaying registry keys.

## Complete minimum workflow
Portable rules keyed to publisher and supported handler type; compare inventory first, propose only supported per-entry actions; export sanitized before/after evidence and exact rollback. No remote deployment or system-wide policy bypass.

## Comparative benchmark and release gate
3 VMs with different app versions and seeded missing handlers; all mismatches shown, zero unsupported modifications, all supported rollback values/types equal baseline.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: export Explorer context menu diagnostic report.

Included in Explorer Doctor; paid support reports only if buyers exist.

## Stop condition
No separate SKU; hold until #4 proven.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
