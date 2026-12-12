# Reliable Checklist Macro

Status: prototype; no production release or measured competitive advantage.

## Implemented slice
Explicit three-second foreground-window capture and verification for a session-only manual workflow checklist. Target identity includes HWND, process ID, process start time, window class and title. User writes a bounded instruction, associates it with the observed window, switches to the target and explicitly verifies the current step. A mismatch never permits completion. No recorded keyboard or mouse events, no input injection, no hidden capture, no background monitoring or consequential action execution.

## Pending
Actual semantic UI Automation selector recording/replay, supported action allowlists and assertions, fail-stop execution, emergency stop qualification, redacted durable workflow recipes. This is a verification/control-plane prototype, not a functioning automatic macro recorder.

## Evidence gate
See [V2 brief](../../docs/products/briefs/12-macro-recorder.md). Test source does not prove execution. Qualify Windows build, real integration and accessibility, both AOT architectures, installer/signing, localization, original assets and comparative outcomes before release. No account, backend, telemetry or payment gate.
