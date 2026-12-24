# Desktop Reset

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. Shortcut repair after a PC or account move is implemented and measured below against Windows' own broken-shortcut resolver; Fences has not been run.

## Implemented slice
Preview and explicitly copy top-level .lnk and .url shortcut files between two separate user-selected local folders. No overwrites, no file relocation, no execution of shortcuts, no shell injection. Compare source hashes at preview and copy time; verify bytes written; report conflicts and failures. Useful for backing up desktop shortcuts and restoring missing links from one's own backup.

## Limitations
Does not resolve shortcut targets, move desktop icons, restore placement, repair changed target paths, or support untrusted backups. Only shortcut file contents are copied; they can refer to programs or URLs, so never open an untrusted restored shortcut. Windows junction/race and real backup/restore tests remain necessary.

## Evidence gate
See [V2 brief](../../docs/products/briefs/03-desktop-organizer.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.

## Shortcut repair after a move (2026-12-16)
**Core job:** after moving to a new PC or user account, get the old desktop shortcuts working again without guessing.

**Incumbents:**
- **Copying the files** (or a migration tool): every moved target stays broken.
- **Windows' own resolver:** what Explorer runs when you open a broken shortcut.
- **Fences:** remembers icon layouts but doesn't retarget shortcuts. It's paid and was not run.

**How it works:**
- **Preview** reads each `.lnk` target as stored. It never resolves or runs it.
- It then tries explicit rules: old home folder → new home folder; Desktop/Documents/Pictures/Music/Videos redirected into a `OneDrive*` folder (or back); Program Files ↔ Program Files (x86); another fixed drive letter; another dotted version folder (`Viewer 2.1` → `Viewer 2.4`, where the rest of the name must match).
- **Exactly one existing candidate** → *will repair*, naming the rules used.
- **Several** → *ambiguous*: copied unchanged, with the candidates listed.
- **None** → *missing*: copied unchanged.
- **Network, URL and shell targets** are copied unchanged.
- The old home folder is guessed from the shortcuts, and can be edited.

**Copy and repair:**
- **Originals are never written.** For a repaired shortcut, the app loads the original, checks it hasn't changed since preview, and changes only the target, a matching working folder and a matching icon path. It saves the result as a **new** file and reads it back. If the read-back doesn't match, the copy is removed.
- Shortcuts that weren't repaired are copied byte for byte, as before.

**Measured** with `tests/DesktopOrganizer.Tests/Fixtures/`:
- `make-migration.ps1` builds 110 shortcuts against an "old" layout, then migrates the targets the way a copy to a new PC does: copied to their new place, with the old one gone.
- `windows-resolve.ps1` runs Windows' resolver; `drive-desk.ps1` drives this app through its real UI.

| Case (count) | Copy only | Windows resolver (`ShellLinkObject.Resolve`, no UI) | Desktop Reset |
|---|---|---|---|
| New user name (20) | 0 | 0 | **20** |
| New user name + Documents moved into OneDrive (20) | 0 | 0 | **20** |
| Program Files → Program Files (x86) (10) | 0 | 0 | **10** |
| Newer version folder (15) | 0 | 0 | **15** |
| New user name + newer version (15) | 0 | 0 | **15** |
| Two newer versions: must not guess (10) | 10 | 10 | **10**, reported ambiguous with both candidates |
| Target not migrated: must stay and be reported (10) | 10 | 10 | **10**, reported missing |
| Still valid (10) | 10 | 10 | **10** |
| **Correct** | 30/110 | 30/110 | **110/110** |
| Pointed at a wrong existing file | 0 | 0 | **0** |

Other results:
- 0 of 110 originals changed (hash before and after).
- Preview plus copy took 11.6 s through the UI, including the confirmation dialog.
- 0 unnamed buttons or text boxes.

**Bug found by the first drive and fixed.** The version rule treated any number as a version, so `Projects\p0` matched `p1`…`p19` and `Viewer0 2.1` matched `Viewer7 2.4`. That made 70 shortcuts "ambiguous": safe, because nothing was guessed, but useless. Only a dotted version may differ now, with a test.

**Limits:**
- Same-author synthetic fixture on one PC. The brief's two-VM migration with 3 display arrangements has not been run.
- The drive-letter rule is unit-tested only.
- Ambiguous shortcuts can't be resolved by picking a candidate in the app yet.
- Icon positions aren't restored, and `.url` files are copied unchanged.
- No timed tasks with users. New strings are not localized.

