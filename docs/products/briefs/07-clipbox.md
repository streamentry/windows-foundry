# 7. Private ClipBox

State: research hypothesis, not implemented or benchmarked. Reviewed 2026-12-12. Original product identity: clipbox.

## Target customer
Developers and support staff copying credentials and snippets

## Verified baseline
CopyQ already ignores documented secret formats. OmniClip's developer describes app source tracking, sensitive-item locking and auto-clear; those claims need hands-on verification.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://copyq.readthedocs.io/en/stable/security.html
- https://www.reddit.com/r/Windows11/comments/1v8t8xn/omniclip_v200_a_free_desktop_mobile_clipboard/

## Job and proposed advantage
A deliberate project snippet workspace that minimizes capture, instead of keeping everything and hoping to detect secrets.

## Complete minimum workflow
Default manual capture or explicit app allowlist; pause on demand; honor exclusion formats before any persistence; encrypted bounded store, no raw clipboard logs, clear expiry visibility, scoped snippet search and safe plain-text paste. Unknown source fails closed in allowlist mode. No guarantees of detecting all secrets.

## Comparative benchmark and release gate
Synthetic 200-item workload, mixed secret signals, unknown source, crash and expiry tests; zero writes for excluded/unknown items under allowlist policy; compare CopyQ configured equivalently; 30% faster retrieval of recurring snippets or lower unwanted retention with equal retrieval.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: clipboard manager only selected apps; offline snippet manager Windows.

Free private capture, clear and export; $14.99 team-independent reusable snippet templates and project collections.

## Stop condition
Stop if allowlist provenance cannot be established reliably or user burden exceeds value.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
