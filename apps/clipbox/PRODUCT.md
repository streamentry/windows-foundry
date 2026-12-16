# Private ClipBox

Status: prototype; no production release. Unwanted retention is measured below against CopyQ 17.0.0; retrieval speed is not, so the brief's gate is not shown.

## Implemented slice
Explicit manual snippet entry or paste into the app. Search session-only named snippets; expire after 5, 30 or 60 minutes; clear all; explicitly copy a selected unexpired item. No clipboard monitoring, background capture or persistence. Copy requests opt out of Windows clipboard history and roaming; failure is reported without fallback. This does not guarantee that other applications cannot read clipboard content.

## Pending
Encrypted persistent storage, source allowlists and exclusion-signal qualification for any future optional capture. No secret-detection guarantee; do not put passwords in the app. Managed strings may remain in memory until garbage collected; expiry is logical removal, not secure erasure.

## Evidence gate
See [V2 brief](../../docs/products/briefs/07-clipbox.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.

## Retention compared with CopyQ 17.0.0 (2026-12-16)
`tests/Clipbox.Tests/Fixtures/clipboard-workload.ps1` (seed 7) put 200 synthetic items on the clipboard, 400 ms apart, each with a unique marker:
- 100 normal snippets;
- 40 fake secrets carrying `ExcludeClipboardContentFromMonitorProcessing`, the format password managers set;
- 30 carrying `CanIncludeInClipboardHistory = 0`;
- 30 token-like fake secrets with no signal at all.

CopyQ ran with its default settings in a separate session (`--session=wfbench`), so the owner's own history was not touched. Its store was audited after a clean exit; the session was then deleted.

| | This app | CopyQ 17.0.0, default |
|---|---|---|
| Normal snippets kept | 0 (only what the user adds by hand) | 100 / 100 |
| Secrets with an exclusion signal kept | 0 / 70 | **0 / 70** (it honours both signals) |
| Secrets with no signal kept | **0 / 30** | 30 / 30, written unencrypted to its history file on exit |

**Reading:**
- **Signalled secrets:** CopyQ already handles them well (the brief's verified baseline), so there is no gap here.
- **Unsignalled secrets:** this is the gap. Any secret copied from a source that doesn't set a signal (a terminal, a web page, a chat) ends up in CopyQ's history on disk. This app keeps nothing it was not explicitly given.
- **The cost:** retrieval is not equal. CopyQ keeps every normal snippet automatically; here the user must add each one.

The brief's gate needs equal retrieval, or ≥30 % faster retrieval of recurring snippets, so it is **not met**. Next is a timed retrieval task with users (`docs/products/USER_STUDY_KIT.md`).

**Limits:**
- CopyQ could be configured further, for example with a command to ignore items matching a pattern such as `sk_live_`. That was not tried; such a filter only catches patterns someone thought of in advance.
- The workload cleared the clipboard at the end, because no previous text was found to restore.

