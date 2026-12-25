# Explorer Doctor

Status: beta; 1.0.2 submitted to the Microsoft Store on 2026-12-25 without the registry permission that got 1.0.0 and 1.0.1 refused; not released (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)). Finding the add-on that slows a right-click menu is measured below against seeded slow handlers and compared with ShellExView 2.01; no timed user tasks yet.

## Implemented slice
Read-only inventory of supported legacy shell verbs and context-menu handlers in selected well-known HKCU/HKLM Classes roots, with scope, class, registry path, display label and valid handler CLSID when present. Search and inspect evidence. The inventory does not load handlers, read/execute command lines, modify registry, claim modern packaged entries are inventoried, or infer causation from presence alone.

## Pending
Timing for folders, drives and modern packaged entries. No admin privileges or shell injection. The app changes no registry setting.

## Evidence gate
See [V2 brief](../../docs/products/briefs/04-context-menu-manager.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.


## Idea #13 functional slice
Generate a portable, reviewable JSON profile from observed legacy registrations; compare with an explicitly pasted baseline by scope, class, verb/handler type and identity. No raw registry paths, command arguments or automatic edits. Baseline-only means not observed, not necessarily removed; skipped scope is flagged. Still pending supported reversible edits, publisher attribution and actual multi-machine comparison qualification.

## Find what slows a right-click menu (2026-12-16)
Enter a file and choose **Find what slows its menu**. The app:
1. **Lists the add-ons that apply.** It finds the legacy context-menu add-ons Windows loads for that file: `*`, `AllFilesystemObjects`, the extension, its ProgIDs (including the user's choice), and `SystemFileAssociations` for the extension and its perceived type. Add-ons that are already turned off in Windows are left out.
2. **Times the menu.** A helper process (the app's own exe started with `--time-menu`; a separate helper exe was left out of the Native AOT package, found 2026-12-23) builds the menu the way Explorer does (`SHParseDisplayName` → `IShellFolder::GetUIObjectOf(IContextMenu)` → `QueryContextMenu`). Third-party add-ons load into that helper, never into the app, and no menu command is ever run. The result is the median of 5 warm builds.
3. **Times each add-on by itself.** For each add-on in turn, a new helper process loads that one add-on and makes the calls Explorer makes to it: create, `IShellExtInit::Initialize`, `QueryContextMenu`. The result is the median of 5 warm repeats. No setting is changed.
4. **Reports the result.** Every add-on that takes at least 100 ms is listed with its time, its CLSID, its file and its publisher. One that does not finish within a minute is listed as hanging, and the run goes on. The rest are listed with their times; one that Windows cannot load is listed as not timed.

**Open installed apps** opens that page in Windows Settings, to change or uninstall the program an add-on belongs to.

**Why it no longer turns add-ons off.** Until 1.0.1 the app wrote the per-user `Shell Extensions\Blocked` key, both to time the menu without each add-on and to turn the slowest one off. A Store package needs the restricted capability `unvirtualizedResources` for that, and Microsoft refused it twice (2026-12-24). The owner chose on 2026-12-25 to drop it.

**Seeded test.** `tests/ContextMenuManager.Tests/Fixtures/` holds:
- four .NET Framework COM handlers (`SlowMenuHandler.cs.txt`), built with the inbox `csc`;
- a per-user registration script (`fixture.ps1`) for a made-up `.wfslowtest` type, so no real menu changes;
- the drive that uses them, `tests/ui/time-menu.ps1`.

The drive sets each handler's delay and only then runs the real app through its UI. "Slow" means a seeded delay of 100 ms or more. Results of 1.0.2 as an installed x64 package on GitHub's Windows Server 2025 runner ([run](https://github.com/streamentry/windows-foundry/actions/runs/51725927624)); the plain exe gave the same verdicts ([run](https://github.com/streamentry/windows-foundry/actions/runs/51725923960)):

| Seeded delays A, B, C, D (ms) | Reported slow (measured ms) | Run time |
|---|---|---|
| 700, 0, 250, 0 | A 701, C 252 | 13 s |
| 0, 400, 0, 150 | B 401, D 151 | 8 s |
| 0, 0, 0, 0 | none | 1 s |
| 0, 0, 0, 120 (just over the threshold) | D 121 | 3 s |
| 90 (just under), 1000, 0, 0 | B 1002 | 15 s |
| 0, 0, 15000, 0 | C hangs | 121 s |

- **Overall:** all 7 slow add-ons found, 0 missed and 0 false alarms; the 17 fast ones, including the 90 ms one, were correctly not flagged. Times were within 2 ms of the seeded delay. The earlier method (one add-on blocked at a time) was within 15–31 ms and took 17 to 136 s for the first five rows, on another PC.
- **Nothing changed:** the drive watches the `Blocked` key from outside the app; it stayed the same.
- **Real file:** `.txt` has 13 legacy add-ons on that runner. None takes more than 7 ms, and one is registered but cannot be loaded.

**ShellExView 2.01 (NirSoft, winget).** It lists 242 shell extensions on this PC with name, type, publisher, file and version, and can disable them. It has **no timing**. All four fixture handlers look identical in a list: the same file, publisher and type. To find the slow one with ShellExView, you disable a candidate, restart Explorer, right-click and judge the delay by eye, then re-enable it, once per candidate (13 for `.txt`). This app measures each candidate in a single unattended run and changes nothing; unlike ShellExView, it cannot turn one off. No timed comparison with people was made.

- **Note on ShellExView:** its export (`/stab`) runs without a prompt, but a later run asked for administrator rights through a Windows prompt. That prompt was not approved.

**Limits.**
- Modern packaged (`IExplorerCommand`) items and Explorer's own items aren't timed.
- Times come from the helper process, not Explorer itself. An add-on that is slow only together with another one is not caught.
- A handler that only slows down inside Explorer, or on a cold first load after sign-in, may not be caught.
- Folders, drives and the desktop background aren't supported yet; only files are.
- The 100 ms threshold is fixed.
- New strings are not localized.

`foundry check context-menu-manager` passes in CI. The drive found 0 unnamed controls.