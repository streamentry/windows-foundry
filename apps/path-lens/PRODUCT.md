# Path Lens

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met.

Inspect the raw Windows PATH, highlight duplicates/empty entries and copy a reviewed cleanup proposal without writing registry state.

## Acceptance
- Read current user and system PATH without expanding environment placeholders. Read only; do not require admin.
- Preserve order and first spelling, deduplicate literal case-insensitive entries (including slash normalization), retain quoted/variable entries if not safely comparable. No assumptions about existence of paths.
- Flag empty slots and generate a proposal; user explicitly copies proposal. Do not modify the current shell, registry or system environment.
- This prototype is diagnostic: other environment variables, editing, backup/restore and change broadcast are future work.
- Paid hypothesis: profiles and diff/history across projects, not basic safe editing or recovery.

## Release evidence
Pending Windows x64/ARM64 build and real UI, Narrator, DPI, AOT, icon, localization, installer, signing, updates and customer validation. Unit test source exists; execution must be verified in CI. No account, entitlement or public release, and no backend beyond anonymous usage statistics (on by default, off in Settings).

## Next competitive milestone (not implemented)
Baseline: PowerToys Environment Variables; Rapid Environment Editor.

Simulate effective PATH order by shell and scope, show competing executables and unresolved variables, compare actual shell resolution, preview reversible user-only fixes; preserve raw types and order.

Acceptance: 20 seeded resolution cases across supported shells: >=95% correct predicted first match; no secret env values logged; exact user registry value/type restoration after edit.

Free: Diagnosis, conflict explanation, backup, safe edit and undo. Pro hypothesis: Per-project environment profiles and reproducible snapshots.

Evidence: [portfolio strategy](../../docs/products/COMPETITIVE_STRATEGY.md). Current source remains a prototype; the above is not a completed feature list.

## V2 product target (supersedes previous generic differentiator; not implemented)

Explain and fix a concrete command-resolution problem, not just edit environment variables.

Choose observed shell context; read process/user/system PATH, PATHEXT and ordered executable candidates; support a user-pasted trusted Get-Command -All report for existing PowerShell sessions; distinguish predicted vs observed, identify stale process environment and propose reversible user-scope diff. Never execute candidate binaries or arbitrary user input.

Benchmark: 30 seeded cases across cmd/PowerShell: duplicates, stale session, aliases, app execution alias, quoted path, PATHEXT; >=95% correct supported first-match diagnosis or explicit unknown, no false confident result; compare PowerToys plus native commands.

Free diagnose, safe edit/undo and report; $14.99 project-specific reproducible environment snapshots.

Full research: [Command Doctor](../../docs/products/briefs/15-path-lens.md). No promotion of prototype status until real evidence.


## Additional functional slice
Added ordered bare-command candidates from observed process PATH/PATHEXT on fixed local drives, no execution. Not actual shell precedence or reversible edits. Windows/test/benchmark evidence remains pending.

## Command Doctor resolution slice (2026-12-15)

What it does: for a bare command name, predicts which file a NEW Command Prompt or Windows PowerShell 5.1 session runs, from the saved system and user PATH (system entries first, as Windows builds it), PATHEXT, the working folder and the shell's built-in names. Optional pasted `where.exe` or `Get-Command -All` output from the affected window is compared with that prediction. Verdicts: Resolves, ShadowedDuplicate, ShellBuiltinWins, AppExecutionAliasWins, StaleSession, NotFound and Unknown. Unknown is returned instead of a guess when an earlier PATH entry cannot be checked (unresolved variable, network path, relative entry without a folder), when an extension is not in PATHEXT, or when PowerShell built-ins cannot be listed. For each shadowed file, the report says what would make it win. It also says when a user-only change cannot work: system PATH entries always come first. It offers at most one reordered user Path (raw, unexpanded text, copy only, never applied). It never proposes promoting an app execution alias. Nothing is executed except one fixed, no-profile `powershell.exe` listing of aliases, functions and cmdlets; no user input is passed to it.

Resolution rules measured with fixture scripts on Windows 11 Pro 26200 (cmd.exe, Windows PowerShell 5.1); `ShellGroundTruthTests` re-verifies them on every run with real shells:
- cmd: current folder first unless `NoDefaultCurrentDirectoryInExePath` is set; then PATH order; PATHEXT order within a folder; quoted entries are searched; relative entries resolve against the current folder; `.ps1` is never run.
- PowerShell 5.1: aliases, functions and cmdlets win (`where` runs Where-Object); the current folder is never searched; within a folder `.ps1` comes before PATHEXT (also before `.exe`); folder order beats extension order; **quoted entries are ignored**.
- Incumbent baseline: `where.exe` returns nothing for a file in a quoted PATH entry that cmd.exe does run, so `where.exe` can disagree with cmd.

Evidence (2026-12-15, Windows 11 Pro 26200 x64, .NET 10.0.405):
- `foundry check path-lens`: 0 warnings, 27/27 tests.
- Real-shell ground truth: 19 shell runs over 8 scenarios. The predicted file equals the file cmd.exe or PowerShell 5.1 actually ran in every run, including not-found and alias cases.
- Seeded benchmark: 32 cases, 32 correct, 0 confident wrong (gate ≥95%, 0 confident wrong). Caveat: the cases were written together with the implementation, so they guard regressions but are not independent evidence.
- UI driven through UI Automation on this PC's real PATH: 0 unnamed controls. Results: `python` gives the user Python 3.12 shadowing the WindowsApps alias; `where` in PowerShell gives ShellBuiltinWins; `where` and `git` in cmd give Resolves; a pasted stale `node` path gives StaleSession. Diagnosis takes 5–34 ms.
- Negative result found by that real run and fixed: the first build offered a reordered PATH that would make the Store python stub win over the real Python. That is now a regression test.

Not done or not verified: PowerShell 7 (not installed here, so unmeasured and not offered), profile-defined aliases without a paste, applying or undoing PATH edits (copy-only for now), and comparative timing against PowerToys Environment Variables or `Get-Command` with real users. No superiority claim. Status remains prototype.
## Real-shell cases ported from the resolver branch (2026-12-19)

Ported from the unmerged `products/command-doctor-resolver` branch, onto this app's own resolver (`CommandResolution.Diagnose`); the branch's second resolver was not ported.

- **Fixtures:** `tests/PathLens.Tests/Fixtures/resolution-cases.json` (33 synthetic cases, 17 cmd and 16 Windows PowerShell 5.1) and the script that recorded them, `resolution-cases.ps1`. Paths are stored as `{R}`/`{WA}` tokens; no personal paths. The ground truth and the where.exe / Get-Command answers are **the branch's run of 2026-12-17** (Windows 10.0.26300, PowerShell 5.1.26100); the script was not re-run here.
- **Replay:** `RealShellCaseReplayTests` feeds each recorded case to `Diagnose` through an in-memory file probe, so it does not depend on the test machine's PATH.

| Resolver | Correct | Unknown | Confidently wrong |
|---|---|---|---|
| Main's resolver before this change | 28/33 | 1 | **4** (c08, p07, c12, p03) |
| After the fixes below | **32/33** | 1 (c09) | **0** |
| `where` (cmd) / `Get-Command` (PowerShell), recorded | 26/33 | – | 7 |

**Real bugs in main found by the cases, now fixed with tests:**
- An entry with spaces around it was trimmed and searched. Re-measured here with cmd stubs: cmd skips an entry with a leading or trailing space; PowerShell 5.1 skips a trailing space but searches an entry with only a leading space. The branch had assumed both skip both. `ShellGroundTruthTests.PathEntryWithSpacesFollowsEachShellsRule` checks all three paddings on both real shells.
- cmd internal commands (for example `ver`) were not modelled, so a `ver.exe` on PATH was predicted to run. Now ShellBuiltinWins; real-shell check added.
- PowerShell also finds a file named exactly as typed, after `.ps1` and PATHEXT, and opens it with its file association. A file without an extension in an earlier folder therefore wins. It is now a candidate, and the summary says "opens" instead of "runs". The real-shell test does not run this case, because it would open an app.
- **Pasted where.exe output gave a false StaleSession** when one folder held `tool.exe` and `tool.cmd`. Re-measured here: where.exe lists one folder's matches alphabetically (`.bat`, `.cmd`, `.exe`). It also searches the working folder when NoDefaultCurrentDirectoryInExePath is set, and it searches entries with a trailing space that cmd skips. The comparison now allows for all three. A where.exe "Could not find files" paste plus a match on a new session's PATH is reported as StaleSession. Only the English message is recognised.
- `PastedNativeOutputRaisesStaleSessionOnlyWhenTheTerminalReallyIsStale` pastes the recorded native answer for every case. Expected: StaleSession exactly for the 3 new-terminal cases where the old terminal disagrees (c15, c17, p13), and none elsewhere.

**Kept as is, on purpose:** an unexpanded `%VAR%` entry before the match stays **Unknown** (c09), although both shells skip it. Main's design prefers Unknown for an unresolved variable.

**Deliberately not ported:**
- The branch's `Resolution.cs`: a second resolver duplicating this one.
- `SessionReport` (one-line clipboard commands that capture a terminal's PATH and Get-Command list). It needs the branch's two-answer window, and that would replace this app's layout.
- The branch's `en-US/Resources.resw`: this window still uses inline strings, so moving to `.resw` is a separate localization change.
- The 88-case set from the older `products/command-doctor-resolution` branch: not ported.

Checks (2026-12-19, Windows 11 Pro x64, .NET 10): `foundry check path-lens` passed with 0 warnings and 35/35 tests (was 27). Real-shell ground truth: 26 runs (was 19), all matching. Seeded benchmark: 32/32. The `foundry validate`: 19 apps valid. win-x64 Native AOT publish: 0 warnings, launch check passed. **Not verified:** the new notes in the real window, ARM64, PowerShell 7, and non-English where.exe output. Status remains prototype, with no superiority claim.

## Finding which file a command runs: measured answers (2026-12-24)
Run with `tests/PathLens.Tests/Fixtures/measure-which-command.ps1.txt`, as administrator, on two GitHub-hosted machines: Windows 11 Enterprise 10.0.26200 (ARM64) and Windows Server 2025 10.0.26100 (x64), with cmd.exe, Windows PowerShell 5.1 and PowerShell 7.6.11. Both gave the same results ([run](https://github.com/streamentry/windows-foundry/actions/runs/51562795298); its logs expire, so the results are copied here).

| Case | cmd.exe runs | `where` lists first | PowerShell 5.1 and 7 run |
|---|---|---|---|
| Two PATH folders hold `tool.cmd` | First folder | First folder | First folder |
| The current folder also holds it | Current folder | Current folder | PATH copy |
| `mixed.cmd`, `mixed.exe`, `mixed.ps1` in one folder | `mixed.exe` | **`mixed.cmd`** | `mixed.ps1` |
| Quoted PATH entry | The file | **Nothing**, exit 1 | Not recognized |
| `dir.cmd` on PATH | Built-in `dir` | **`dir.cmd`** | Alias for `Get-ChildItem` (`Get-Command` only, not run) |

`Get-Command` agreed with what PowerShell ran in rows 1, 3 and 4; it was not asked in row 2.

- `where tool` in PowerShell prints nothing (`where` is an alias); `where.exe tool` works. `where /q` exits 0 when found and 1 when not.
- `curl` is an alias for `Invoke-WebRequest` in PowerShell 5.1 and `curl.exe` in 7. `where.exe curl` gives `curl.exe` in both.
- An environment block made for a new process has the system PATH first, then the user PATH. An already open process kept its old PATH; setting `$env:Path` from the saved machine and user values fixed it.
- The Python Store alias existed only on Server 2025 (0 bytes, reparse point). `where python` and `Get-Command python` both name it; `python --version` prints "Python was not found..." and exits 9009.

Not tested: a home PC, Windows Terminal, the Settings pages, a real Python beside the alias. PowerShell 7 was measured with the shell itself, not with this app, which does not support it.

The public guide `/windows/guides/which-command-windows/` uses these results (`site/src/data/guides.ts`). Update both together.

## When a command "is not recognized": measured answers (2026-12-24)
Run with `tests/PathLens.Tests/Fixtures/measure-not-recognized.ps1.txt`, as administrator, on the same two kinds of GitHub-hosted machine: Windows 11 Enterprise 10.0.26200 (ARM64) and Windows Server 2025 10.0.26100 (x64), with cmd.exe, Windows PowerShell 5.1 and PowerShell 7.6.11. Both gave the same results. The script in its present form is the [second run](https://github.com/streamentry/windows-foundry/actions/runs/51582902891); the [first run](https://github.com/streamentry/windows-foundry/actions/runs/51582285262) had no npx, `npm prefix`, `sysconfig` or PATH listing cases, and is the source of the two long search times. The logs expire, so the results are copied here.

Demand, read 2026-12-24: Stack Overflow questions with this error have 3.5M (pip), 2.5M (git), 1.5M (ng), 1.5M (javac) and 1.4M (adb) views; Google completes the sentence with "windows 11", "batch file", "cmd" and "python" (no volumes).

| PATH entry | cmd.exe | PowerShell 5.1 and 7 |
|---|---|---|
| The folder; also with a final backslash, or with a space inside its name | Runs | Runs |
| The program file instead of its folder | Not recognized | Not recognized |
| Space after the entry | Not recognized | Not recognized |
| Space before the entry | Not recognized | Runs |
| In quotation marks | Runs | Not recognized |
| No semicolon before the next entry | Not recognized | Not recognized |

- PowerShell 5.1 says "is not recognized as the name of a cmdlet, function, script file, or operable program"; PowerShell 7 says "as a name of a cmdlet, function, script file, or executable program".
- Exit codes for a missing name: `cmd /c` returns 1; `%errorlevel%` in a batch file is 9009.
- An unquoted path with a space fails with the part before the space as the name. In quotation marks it runs in cmd.exe; PowerShell prints the text unless `&` stands in front.
- cmd.exe does not find `script.ps1` as `script`; PowerShell does. Neither finds `shelltool.sh` as `shelltool`. cmd.exe runs a program in the current folder; PowerShell needs `.\`.
- Without System32 in PATH, `ping` and `where` are not recognized and `echo` works. In a batch file, `ping` is not recognized after `set path=C:\data`.
- A batch file saved as UTF-16 fails on its first line with unreadable characters. UTF-8 with a byte order mark works on these builds; older builds were not tested.
- The npm package `cowsay` in a project folder is not recognized there; `npx cowsay` runs it. `npm prefix -g` prints a folder; no global package was added to confirm it.
- With only Python's own folder in PATH, `pip` is not recognized; `python -m pip` works, and `sysconfig.get_path('scripts')` names the `Scripts` folder. `py -m pip` works too, but used Python 3.15 where `python` was 3.12 or 3.13.
- `where /r "%ProgramFiles%" git.exe` took 113 s (x64) and 173 s (ARM64); limited to `%ProgramFiles%\Git` it took 3 s on x64. It lists several copies.
- `setx PATH "%PATH%;<folder>"` with a PATH of 1,390 characters warned, saved 1,024 characters, dropped the existing user entry, did not add the folder and reported SUCCESS. With a short PATH it copied System32 into the user PATH.
- `[Environment]::SetEnvironmentVariable` on the user PATH replaced `%TEMP%` with its value and changed the registry type to plain text. The guide does not suggest it.

Not tested: a home PC, Windows Terminal, the Environment Variables window, react-scripts, ng, ts-node, and this app on these cases.

The public guide `/windows/guides/not-recognized-internal-external-command/` uses these results (`site/src/data/guides.ts`). Update both together.
