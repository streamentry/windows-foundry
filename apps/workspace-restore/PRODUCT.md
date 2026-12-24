# Project Recovery

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. On a synthetic 12-resource project it beat a tuned PowerToys Workspaces 0.102.3290.0 on recovery time, duplicates and reporting (below). One machine; layout, links and a missing monitor are not covered.

## Implemented slice
Explicit, portable project checkpoint: title, next action (idea #9), user-entered local file/folder paths and HTTP(S) links. Save a new JSON checkpoint to a user-selected local path without overwriting; load and validate a checkpoint; inspect which local resources exist; explicitly open one verified folder or HTTP(S) URL. Files are verified but not automatically launched. Nothing closes or restores unrelated windows. URLs are never probed in the background.

## Resume (new)
**Resume project** checks every resource in the checkpoint and reads what is already on screen: File Explorer and Notepad window titles and their tabs, read-only, through UI Automation. It then:
- opens only what is not already showing: folders in File Explorer, files in their default app;
- confirms each one actually appeared;
- lists each resource as opened and confirmed, already open, missing, or not confirmed.

**Retry not confirmed** reopens only the failures. Links are not opened by Resume. Nothing is ever closed, moved or captured automatically.

## Limitations
Checkpoint is plaintext; never include credentials or sensitive URLs. No automatic capture of open applications, browser sessions, unsaved work, window layout or executable launch. No forced close, network scan, imported script execution or automatic launch. Explicit opening of a URL uses the default browser and may access the internet.

## Evidence gate
See [V2 brief](../../docs/products/briefs/01-workspace-restore.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.

## Compared with PowerToys Workspaces 0.102.3290.0 (2026-12-17)
**The fixture:** `Fixtures/project-fixture.ps1` makes a synthetic project of 8 folders and 4 text files. `Fixtures/compare-workspaces.ps1` closes everything, prepares a scenario, starts one tool and watches the screen for 30 s through UI Automation. Two scenarios:
- **Clean:** all 12 resources closed.
- **Changed:** "archive" renamed to "archive-2026", and the "specs" and "exports" folders already open.

**Workspaces capture as saved by its editor** (8 File Explorer windows plus Notepad): **4/12 ready**. All 8 File Explorer windows reopened at "Home", because the capture stored no folder. The 4 files reappeared only because Notepad restores its own previous session.

**Tuned Workspaces** has each File Explorer entry given its folder as a command-line argument, the same as typing it in the editor, and the unrelated Settings windows removed. It was started the way its desktop shortcut starts it (`PowerToys.WorkspacesLauncher.exe {id}`), because the editor's Launch button did not respond to the harness.

Three runs each; times are when the last resource appeared, median (range):

| | Tuned Workspaces | Project Recovery |
|---|---|---|
| Clean: ready | 12/12 every run | 12/12 every run |
| Clean: time | 16.2 s (15.5–16.8) | **4.8 s (4.6–4.8)**, 70 % less |
| Changed: present resources ready | 11/11 | 11/11 |
| Changed: time | 16.2 s (16.1–17.0) | **3.5 s (3.5–3.9)**, 78 % less |
| Changed: duplicate windows | **2** (the two folders that were already open) | **0** |
| Changed: stray windows | 1 ("Documents", opened for the renamed folder) | 0 |
| Changed: missing folder reported | No (not in the window or its log) | **Yes** ("Missing 1" with the path) |
| Windows closed by force | 0 | 0 |

**Against the brief's gate:** supported resources ready ≥ 90 %, met (100 %); recovery time 30 % lower, met (70 % and 78 %); zero forced closes, met. **Workspaces still wins on layout:** it puts every window back in place, and Project Recovery does not position windows.

**A bug this run found, now fixed:** WinUI text boxes separate lines with a lone carriage return. The app split only on `\n`, so any list of two or more resources typed into the box was rejected as one invalid line. `SplitLines` fixes it, with a test.

**Not covered:**
- browser links, which Resume does not open;
- a missing monitor;
- other editors, such as VS Code;
- per-user timing.

The same fixture, one machine and synthetic resources were used throughout. The test project at `C:\wfrec` is left in place.

`foundry check workspace-restore`: 0 warnings, 18/18 tests (12 new for resume planning, tab names and line splitting).

