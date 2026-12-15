# 8. Photo Rescue Import Review

State: exact-copy import audit implemented; synthetic exact-copy benchmark against Czkawka CLI 12.0.2 recorded in apps/duplicate-finder/PRODUCT.md (2026-12-15). Edited-copy detection added 2026-12-16: 100/100 held-out synthetic copies at 98% precision vs Czkawka similar-images 77/100. Quarantine, real-photo corpus and the 500-pair labelled corpus are not done. Reviewed 2026-12-12. Original product identity: duplicate-finder.

## Target customer
Families consolidating phone exports, RAW and edited copies

## Verified baseline
Czkawka has configurable perceptual matching and documents false positives; KeepOne claims side-by-side comparisons, byte verification and undo.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://github.com/qarmin/czkawka/blob/master/instructions/FAQ.md
- https://www.dhinovatech.com/KeepOne/

## Job and proposed advantage
Verify a new phone import against the existing archive without silently throwing away distinct originals or edits.

## Complete minimum workflow
Read-only import audit; classify exact copies, derivatives, burst shots, RAW/JPEG companions and unknowns separately; flag metadata differences and low confidence; propose copy plan for missing originals; quarantine only user-approved duplicates with reversible manifest. No auto-deletion.

## Comparative benchmark and release gate
Labeled 500-pair corpus including edits and near-identical faces; 100% byte-verified exact groups, >=95% precision for proposed derivative groups, zero distinct originals marked automatically disposable, restore all supported quarantined items. Compare KeepOne/Czkawka review time.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: compare phone photo backup with PC; find missing photos from backup.

Free audit, exact checks and restore; $19.99 for large reusable import sessions and archive reports.

## Stop condition
Stop if families only want generic duplicate removal or safe provenance unavailable.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
