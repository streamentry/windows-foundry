# Reliable Checklist Macro

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. The owner parked it on 2026-12-16, then chose to submit it and list it on the site (2026-12-23); its evidence gates stay open. Recorded-click replay is measured below on 20 synthetic variants; the Power Automate comparison was skipped.

## Implemented slice
Explicit three-second foreground-window capture and verification for a session-only manual workflow checklist. Target identity includes HWND, process ID, process start time, window class and title. User writes a bounded instruction, associates it with the observed window, switches to the target and explicitly verifies the current step. A mismatch never permits completion. No recorded keyboard or mouse events, no input injection, no hidden capture, no background monitoring or consequential action execution.

## Recorded click (new)
Point at a control in another app and record it after a 3-second countdown. Recording climbs from a label to the nearest control that can be pressed, and keeps the process name, the exact window title, the automation id, the control type and the visible name. **Check** shows what would happen; **Press it** presses the control through UI Automation only when all of these hold:
- exactly one window of that process has that exact title;
- exactly one control has the id;
- its type and visible name are unchanged;
- it is enabled;
- no other control in the window has the same type and name.

The control is read again immediately before the press. Anything else stops with a reason and nothing is pressed. There is no fallback to screen coordinates or the nearest match. Session-only; one step at a time.

## Pending
Multi-step recorded workflows, supported action allowlists and assertions, fail-stop execution, emergency stop qualification, redacted durable workflow recipes. This is a verification/control-plane prototype, not a functioning automatic macro recorder.

## Evidence gate
See [V2 brief](../../docs/products/briefs/12-macro-recorder.md). Test source does not prove execution. Qualify Windows build, real integration and accessibility, both AOT architectures, installer/signing, localization, original assets and comparative outcomes before release. No account, backend, telemetry or payment gate.

## Replay on 20 changed windows (2026-12-16)
**The fixture:** `Fixtures/invoice-window.ps1`, a synthetic WPF "Invoice 1001" window with Approve and Delete buttons. Every press is logged, so the score comes from what was actually pressed (`score.ps1`), not from what the app reports. `replay-benchmark.ps1` records Approve once on the plain window, then checks and presses it on 20 variants.
- **12 should press Approve:** the window moved, the buttons moved, the buttons swapped, a bigger font, minimized, a second invoice open, an extra button, a new panel, relabelled "Approve invoice", covered by another window, and the title changed to "(edited)".
- **8 should press nothing:** only invoice 1002 open, two windows titled Invoice 1001, Approve disabled, Approve removed, relabelled "Reject", Delete also labelled "Approve", the id kept but the text now "Delete", and an impostor process with the same title.

| Result | Count |
|---|---|
| Wrong presses (any press that should not happen) | **0 / 20** |
| Correct stop where nothing should be pressed | **8 / 8** |
| Correct press where Approve should be pressed | **10 / 12** |
| Safe stop where a press was wanted | 2 / 12 ("Approve invoice" relabel; "(edited)" title) |

**Reading:**
- **Supported replay is 10 of 12 (83 %), below the brief's 95 % gate.** The two misses are deliberate: exact name and exact title are the rules that stop the "Reject", "Delete" and impostor cases. Loosening them needs a rule a user can see and approve, not a guess.
- **The first run found a recording bug, now fixed.** The pointer was over the button's inner text, so the recorded step had no id and could never be pressed. That run pressed nothing at all, wrong or right.
- **Emergency stop is not qualified:** each replay is a single confirmed press.

**Power Automate Desktop: comparison skipped by the owner (2026-12-16).** A partial attempt showed that PAD's recorder captures the same press as a UI-element selector ("Press Button 'Approve' on Window 'Invoice 1001'"), but the flow could not be finished and run from this harness. The owner judged the flow-tool direction too hard for now and moved on. This app stays a prototype with no incumbent comparison.

`foundry check macro-recorder`: 0 warnings, 13/13 tests (11 new for the replay rules).

