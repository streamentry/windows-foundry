# Private ClipBox

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. Opt-in allowlist capture is implemented and measured below against CopyQ 17.0.0: equal capture from the allowed app, far less unwanted retention. Retrieval speed with users is not measured.

## Implemented slice
Explicit manual snippet entry or paste into the app, plus opt-in capture (off by default) of text copied from apps the user names. Search session-only named snippets; expire after 5, 30 or 60 minutes; clear all; explicitly copy a selected unexpired item. No clipboard monitoring, background capture or persistence. Copy requests opt out of Windows clipboard history and roaming; failure is reported without fallback. This does not guarantee that other applications cannot read clipboard content.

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

## Allowlist capture compared with CopyQ 17.0.0, same run (2026-12-16)
**What the new capture mode does:**
- **Off by default.** When on, it keeps text only when the clipboard owner is an app the user named.
- **Fails closed** when the owner is unknown, when the source sets `ExcludeClipboardContentFromMonitorProcessing`, `Clipboard Viewer Ignore` or `CanIncludeInClipboardHistory = 0`, and when the clipboard changes between the owner check and the read (Windows clipboard sequence number).
- **Checks before reading.** Text is read only after the source passes.
- **Reports what it skipped.** The status line gives counts and reasons, for example "Skipped 90: 70 the source asked not to be recorded, 20 app not on your list".

**The run** (`Fixtures/compare-copyq.ps1`, seed 7, 500 ms apart): 200 items, interleaved from two source processes that write the clipboard from their own window, as Notepad does.
- **The "editor"** is a renamed PowerShell copy, `snippet-editor.exe`, and is the only app on ClipBox's list. It copied 100 snippets and 10 unsignalled fake secrets.
- **The "terminal"** (PowerShell) copied 90 fake secrets: 40 with the exclusion format, 30 with the history opt-out and 20 with no signal.

ClipBox and CopyQ (defaults, separate session, deleted afterwards) ran at the same time. ClipBox was audited by searching each marker; CopyQ by reading its whole history.

| Kept | ClipBox (allowlist: snippet-editor) | CopyQ 17.0.0, default |
|---|---|---|
| Copies from the allowed editor (100 snippets + 10 secrets) | **110 / 110 captured**, 100 retained (its 100-item limit dropped the 10 oldest) | 110 / 110 |
| Terminal secrets with exclusion format | 0 / 40 | 0 / 40 |
| Terminal secrets with history opt-out | 0 / 30 | **6 / 30** (6–7 in three runs) |
| Terminal secrets with no signal | **0 / 20** | 20 / 20 |
| Total fake secrets kept | **9** (all from the editor the user allowed) | 36 |

**Reading:**
- **Retrieval:** equal for everything copied from allowed apps, apart from the 100-item limit (CopyQ keeps 200 by default).
- **Unwanted retention:** 75 % lower (9 vs 36 fake secrets). Every secret ClipBox kept came from the app the user trusted.
- **What a list cannot stop:** an allowlist does not stop a secret copied from an allowed app. That is a limit of the approach, and why the app makes no secret-detection claim.
- **An unexplained CopyQ result:** with native clipboard writes, CopyQ kept 6 of 30 history-opt-out secrets. With .NET/OLE writes it kept 0 of 30 (the earlier section).

**Bugs this run found in the first version, now fixed:**
- **No retry.** Reads failed while CopyQ held the clipboard open: 21 "no text" skips. Retrying briefly while the content is unchanged fixed it.
- **A time-of-check gap.** Nothing confirmed the text still belonged to the checked owner; the sequence-number check closes that gap.
- **Unreadable list.** The list creates only visible rows, so the audit searches each marker instead of reading the list.

**Limits:**
- One seed, synthetic stand-in apps rather than real editors or terminals.
- No timed retrieval task with users: the brief's ≥30 % retrieval gate is not shown.
- Capture is memory-only; nothing is written to disk.
- New strings are not localized.

`foundry check clipbox`: 0 warnings, 11/11 tests (9 new for the capture policy and captured-item rules).

