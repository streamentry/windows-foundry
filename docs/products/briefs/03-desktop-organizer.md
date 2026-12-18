# 3. Desktop Reset

State: rule-based shortcut repair implemented; synthetic 110-shortcut migration 110/110 correct vs Windows resolver 30/110, 0 wrong targets, 0 originals changed (apps/desktop-organizer/PRODUCT.md, 2026-12-16). Two-VM run and Fences comparison pending. Reviewed 2026-12-12. Original product identity: desktop-organizer.

## Target customer
Hybrid-office workers using several desks and remote desktops

## Verified baseline
Fences 6 explicitly remembers monitor, resolution and DPI group layouts automatically.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://forums.stardock.com/514099/question-about-fences-4-now-6-features-and-bug-fixes

## Job and proposed advantage
Reconstruct desktop shortcuts on a replacement PC or clean shell layout, not just dock transitions.

## Complete minimum workflow
Read-only inventory and portable logical shortcut mapping with missing-target resolution. Preview restore, user-approved placement, reversible snapshot; never move actual documents or execute shortcut targets. Only supported shell integration.

## Comparative benchmark and release gate
Migrate 100 shortcuts between two Windows VMs with changed home directory and 3 display arrangements; report all missing targets, >=95% correct supported links, zero overwritten originals; compare Fences snapshots/export.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: restore desktop icons new computer; backup desktop shortcuts.

Free inventory and recovery; $14.99 reusable migration profiles if demand.

## Stop condition
Hold if Windows Backup/Fences already handles user cases or safe layout APIs unavailable.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
