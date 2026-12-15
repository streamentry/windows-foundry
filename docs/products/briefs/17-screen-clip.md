# 17. Bug Report Capsule

State: prototype slice (2026-12-15). One-window capture with Windows.Graphics.Capture, masks, and a verified PNG+Markdown ZIP are implemented. Boundary test: 0 occluder pixels on a covered GDI window. Redaction benchmark: 0 leaked seeded pixels in 100 frames. PrintWindow was measured unreliable and dropped. GPU-window ground truth, recording/trim, the incumbent benchmark and the user study are pending; see apps/screen-clip/PRODUCT.md. Reviewed 2026-12-12. Original product identity: screen-clip.

## Target customer
QA and support staff reporting reproducible application defects

## Verified baseline
ScreenToGif already records, edits and obfuscates frames. Microsoft deprecated Steps Recorder and recommends other recording tools.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://github.com/NickeManarin/ScreenToGif/wiki/Help-%E2%96%AA-Editor-%E2%9C%8F%EF%B8%8F-%E2%96%AA-Ribbon
- https://learn.microsoft.com/en-us/windows/whats-new/deprecated-features

## Job and proposed advantage
Create a small redacted reproduction bundle that another engineer can act on without a follow-up question.

## Complete minimum workflow
Explicit window capture, user-confirmed repro steps, selected app/OS version, expected/actual fields, solid-mask redaction rendered into exported frames, no captured keystroke text, offline ZIP with MP4/GIF, Markdown and sanitized metadata; inspect final decoded frames before share.

## Comparative benchmark and release gate
10 QA users create same 15s defect bundle; 30% faster than ScreenToGif plus manual ticket template; blinded reviewers reproduce >=8/10 seeded issues; zero seeded sensitive pixels in masked exported regions.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: replacement Windows Steps Recorder bug report; redact screen recording offline.

Free capture, redaction and bundle; $19.99 reusable ticket templates and export presets.

## Stop condition
Stop if recording APIs cannot reliably honor capture boundaries or report quality no better.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
