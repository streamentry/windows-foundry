# Explorer Doctor

Status: beta; 1.0.0 refused by the Microsoft Store on 2026-12-24 because of the registry permission, 1.0.1 submitted that day, not released (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)). Finding the add-on that slows a right-click menu is measured below against seeded slow handlers and compared with ShellExView 2.01; no timed user tasks yet.

## Implemented slice
Read-only inventory of supported legacy shell verbs and context-menu handlers in selected well-known HKCU/HKLM Classes roots, with scope, class, registry path, display label and valid handler CLSID when present. Search and inspect evidence. The inventory does not load handlers, read/execute command lines, modify registry, claim modern packaged entries are inventoried, or infer causation from presence alone.

## Pending
Timing for folders, drives and modern packaged entries. No admin privileges or shell injection. Registry changes are limited to the tagged per-user Blocked values described under "Find what slows a right-click menu".

## Evidence gate
See [V2 brief](../../docs/products/briefs/04-context-menu-manager.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.


## Idea #13 functional slice
Generate a portable, reviewable JSON profile from observed legacy registrations; compare with an explicitly pasted baseline by scope, class, verb/handler type and identity. No raw registry paths, command arguments or automatic edits. Baseline-only means not observed, not necessarily removed; skipped scope is flagged. Still pending supported reversible edits, publisher attribution and actual multi-machine comparison qualification.

## Find what slows a right-click menu (2026-12-16)
Enter a file and choose **Find what slows its menu**. The app:
1. **Lists the add-ons that apply.** It finds the legacy context-menu add-ons Windows loads for that file: `*`, `AllFilesystemObjects`, the extension, its ProgIDs (including the user's choice), and `SystemFileAssociations` for the extension and its perceived type. Add-ons already blocked by someone else are left out.
2. **Times the menu.** A helper process (the app's own exe started with `--time-menu`; a separate helper exe was left out of the Native AOT package, found 2026-12-23) builds the menu the way Explorer does (`SHParseDisplayName` → `IShellFolder::GetUIObjectOf(IContextMenu)` → `QueryContextMenu`). Third-party add-ons load into that helper, never into the app, and no menu command is ever run. The result is the median of 5 warm builds.
3. **Times it without each add-on.** For each add-on in turn, it adds a value to the **per-user** `Shell Extensions\Blocked` key (no administrator rights needed), times the menu again, and removes the value. Each temporary value is tagged "Explorer Doctor timing test (temporary)". Only values with that tag are ever removed, so values set by others are never touched. Any left behind by an interrupted run are removed when the app next starts.
4. **Reports the result.** Every add-on that saves at least 100 ms is listed with how much it adds, its CLSID, its file and its publisher. The rest are listed with their times.

**Turn off the slowest add-on for me** writes the same per-user Blocked value with its own tag. **Turn back on** removes only values carrying that tag.

**Seeded test.** `tests/ContextMenuManager.Tests/Fixtures/` holds:
- four .NET Framework COM handlers (`SlowMenuHandler.cs.txt`), built with the inbox `csc`;
- a per-user registration script (`fixture.ps1`) for a made-up `.wfslowtest` type, so no real menu changes;
- a UI Automation drive (`drive.ps1`).

The drive sets each handler's delay and only then runs the real app through its UI. "Slow" means a seeded delay of 100 ms or more.

| Seeded delays A, B, C, D (ms) | Reported slow (estimated ms) | Run time | Left blocked |
|---|---|---|---|
| 700, 0, 250, 0 | A 724, C 271 | 122 s | 0 |
| 0, 400, 0, 150 | B 415, D 169 | 77 s | 0 |
| 0, 0, 0, 0 | none | 17 s | 0 |
| 0, 0, 0, 120 (just over the threshold) | D 130 | 30 s | 0 |
| 90 (just under), 1000, 0, 0 | B 1001 | 136 s | 0 |

- **Overall:** all 6 slow add-ons found, 0 missed and 0 false alarms; the 14 fast ones, including the 90 ms one, were correctly not flagged. Estimates were within 15–31 ms of the seeded delay.
- **Turn off:** "Turn off the slowest" took the 1,010 ms menu to about 305 ms (the remaining 250 ms handler accounts for the rest). "Turn back on" restored about 1,010 ms, with 0 values left behind.
- **Real file on this PC:** `.txt` has 13 real legacy add-ons (Defender, sharing, OneDrive, Work Folders, Send To…). Its menu takes about 150 ms, no add-on adds more than 18 ms, and the run took 23 s.

**ShellExView 2.01 (NirSoft, winget).** It lists 242 shell extensions on this PC with name, type, publisher, file and version, and can disable them. It has **no timing**. All four fixture handlers look identical in a list: the same file, publisher and type. To find the slow one with ShellExView, you disable a candidate, restart Explorer, right-click and judge the delay by eye, then re-enable it, once per candidate (13 for `.txt`). This app measures each candidate in a single unattended run and restores everything. No timed comparison with people was made.

- **Note on ShellExView:** its export (`/stab`) runs without a prompt, but a later run asked for administrator rights through a Windows prompt. That prompt was not approved.

**Limits.**
- Modern packaged (`IExplorerCommand`) items and Explorer's own items aren't timed.
- Times come from the helper process, not Explorer itself.
- A handler that only slows down inside Explorer, or on a cold first load after sign-in, may not be caught.
- Folders, drives and the desktop background aren't supported yet; only files are.
- The 100 ms threshold is fixed.
- New strings are not localized.

`foundry check context-menu-manager`: 0 warnings, 17/17 tests (11 new). UIA drive: 0 unnamed buttons or text boxes.