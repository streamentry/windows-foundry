# Private ClipBox

Status: prototype; no production release or measured competitive advantage.

## Implemented slice
Explicit manual snippet entry or paste into the app. Search session-only named snippets; expire after 5, 30 or 60 minutes; clear all; explicitly copy a selected unexpired item. No clipboard monitoring, background capture or persistence. Copy requests opt out of Windows clipboard history and roaming; failure is reported without fallback. This does not guarantee that other applications cannot read clipboard content.

## Pending
Encrypted persistent storage, source allowlists and exclusion-signal qualification for any future optional capture. No secret-detection guarantee; do not put passwords in the app. Managed strings may remain in memory until garbage collected; expiry is logical removal, not secure erasure.

## Evidence gate
See [V2 brief](../../docs/products/briefs/07-clipbox.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.
