# Project Recovery

Status: prototype; no production release or measured competitive advantage.

## Implemented slice
Explicit, portable project checkpoint: title, next action (idea #9), user-entered local file/folder paths and HTTP(S) links. Save a new JSON checkpoint to a user-selected local path without overwriting; load and validate a checkpoint; inspect which local resources exist; explicitly open one verified folder or HTTP(S) URL. Files are verified but not automatically launched. Nothing closes or restores unrelated windows. URLs are never probed in the background.

## Limitations
Checkpoint is plaintext; never include credentials or sensitive URLs. No automatic capture of open applications, browser sessions, unsaved work, window layout or executable launch. No forced close, network scan, imported script execution or automatic launch. Explicit opening of a URL uses the default browser and may access the internet.

## Evidence gate
See [V2 brief](../../docs/products/briefs/01-workspace-restore.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.
