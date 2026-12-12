# Desktop Reset

Status: prototype; no production release or measured competitive advantage.

## Implemented slice
Preview and explicitly copy top-level .lnk and .url shortcut files between two separate user-selected local folders. No overwrites, no file relocation, no execution of shortcuts, no shell injection. Compare source hashes at preview and copy time; verify bytes written; report conflicts and failures. Useful for backing up desktop shortcuts and restoring missing links from one's own backup.

## Limitations
Does not resolve shortcut targets, move desktop icons, restore placement, repair changed target paths, or support untrusted backups. Only shortcut file contents are copied; they can refer to programs or URLs, so never open an untrusted restored shortcut. Windows junction/race and real backup/restore tests remain necessary.

## Evidence gate
See [V2 brief](../../docs/products/briefs/03-desktop-organizer.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.
