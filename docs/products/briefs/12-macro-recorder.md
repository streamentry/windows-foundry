# 12. Reliable Checklist Macro

State: prototype. Recorded-click replay measured 2026-12-16 on 20 synthetic variants: 0 wrong presses, 8/8 correct stops, 10/12 supported (below the 95 % gate). Power Automate comparison skipped by the owner; app parked. Reviewed 2026-12-12. Original product identity: macro-recorder.

## Target customer
Office operators repeating a narrow desktop workflow

## Verified baseline
Power Automate desktop already records UIA/MSAA selectors and browser flows; selectors are not a moat.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://learn.microsoft.com/en-us/power-automate/desktop-flows/ui-elements
- https://learn.microsoft.com/en-us/power-automate/desktop-flows/recording-flow

## Job and proposed advantage
Run a small approved workflow as an inspectable checklist that fails safely when UI meaning changes.

## Complete minimum workflow
User starts/stops recording visibly; support explicit target windows and allowed selectors, parameterize known text without storing secret fields, step assertions and preview, fail closed on ambiguity, user confirms consequential actions; no arbitrary unattended actions or hidden keylogging.

## Comparative benchmark and release gate
20 benign workflows with DPI, renamed controls, stale target and focus changes; >=95% supported replay, 0 wrong-target side effects, emergency stop <=1s. Compare Power Automate setup and recovery; 30% lower median setup/repair time.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: desktop macro stops working when window moves; simple UI automation Windows.

Free one checklist, safety and export; $29.99 for reusable parameterized steps and templates.

## Stop condition
Defer until narrow workflow beats Power Automate and selectors can be qualified.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
