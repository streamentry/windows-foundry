# Path Lens

Status: prototype; no signed installer or release approval. Command resolution for cmd and Windows PowerShell 5.1 is measured against real shells below (88 cases, compared with where.exe and Get-Command). PowerToys was not compared, and there is no real-user evidence.

Inspect the raw Windows PATH, highlight duplicates/empty entries and copy a reviewed cleanup proposal without writing registry state.

## Acceptance
- Read current user and system PATH without expanding environment placeholders. Read only; do not require admin.
- Preserve order and first spelling, deduplicate literal case-insensitive entries (including slash normalization), retain quoted/variable entries if not safely comparable. No assumptions about existence of paths.
- Flag empty slots and generate a proposal; user explicitly copies proposal. Do not modify the current shell, registry or system environment.
- This prototype is diagnostic: other environment variables, editing, backup/restore and change broadcast are future work.
- Paid hypothesis: profiles and diff/history across projects, not basic safe editing or recovery.

## Release evidence
Pending Windows x64/ARM64 build and real UI, Narrator, DPI, AOT, icon, localization, installer, signing, updates and customer validation. Unit test source exists; execution must be verified in CI. No telemetry, account, backend, entitlement, or public release.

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

## Command resolution, measured (2026-12-16)
"Explain" predicts what runs when you type a command in **cmd** or **Windows PowerShell 5.1**, and why. It never runs anything; it reads the registry PATH, PATHEXT and the folder you give.
- **Winner.** The program that runs, or the built-in that wins: a cmd internal command, a PowerShell alias or a PowerShell function.
- **Not run.** Each other candidate, with the reason it loses: a later PATH entry, PATHEXT order in the same folder, or a .ps1 script first in PowerShell.
- **Stale terminal (optional).** Paste the shell's PATH. The app lists folders added or removed since that terminal started, and says what a new terminal would run instead.
- **Where the folders come from.** The App Execution Alias (Store stub) in `WindowsApps` is identified. A copy in the system PATH always beats the user PATH, and the report says that reordering the user PATH cannot change this.
- **Fix.** When the Store stub hides an installed copy, the app offers a copy-only user PATH that moves one entry, keeping every other entry's spelling. Nothing is written.
- **Limits stated, not guessed.** Profile aliases and functions (PowerShell), doskey macros and AutoRun (cmd), network PATH entries, and PowerShell's fallback to `Get-<name>`.

**How it was measured.** Every rule comes from real runs on Windows 11 Pro 26200, never from documentation alone. `tests/PathLens.Tests/Fixtures/measure-resolution.ps1` stages each case:
- marker programs built with the inbox .NET Framework `csc`, plus `.cmd`/`.bat`/`.ps1` markers;
- each case runs in `cmd /d /c` and in `powershell -NoProfile`, recording which file printed its path;
- `where.exe` and `Get-Command` are recorded in the same environment.

Set 1 (22 setups × 2 shells) was used to derive the rules. Set 2 (22 new setups) was measured afterwards as a **held-out** check. Raw results: `Fixtures/measured-2026-12-16-set1.tsv` and `-set2.tsv`.

| First match correct | Set 1 (rules derived) | **Set 2 (held out)** |
|---|---|---|
| **Command Doctor** | 44 / 44 | **44 / 44** |
| `where.exe` (commonly used in both shells) | 27 / 44 | 29 / 44 |
| `Get-Command` (PowerShell cases only; it is the session itself) | 22 / 22 | 22 / 22 |

Behaviour that surprised us, all measured:
- In a folder with both `tool.cmd` and `tool.exe`, both shells run the `.exe` (PATHEXT order), but `where.exe` lists the `.cmd` first.
- PowerShell runs `tool.ps1` before `tool.exe`, even in the same folder.
- cmd searches the current folder first; PowerShell never does, yet `where.exe` reports the current-folder copy.
- cmd strips quotes from a quoted PATH entry and uses it; PowerShell skips it, and so does `where.exe`, which is wrong for cmd.
- A PATH entry with a trailing space is skipped by both shells; `where.exe` uses it.
- `dir`, `type`, `echo`, `copy`, `cls` and `mkdir` never reach a program of the same name in cmd. `sort`, `where`, `curl`, `cat`, `ls`, `diff`, `mkdir`, `more` and `help` never reach one in PowerShell 5.1.

**Honest comparison.** `Get-Command` is exact for an open PowerShell session, and this app cannot beat that. The app's advantages:
- it covers cmd;
- it explains *why*, including system PATH before user PATH;
- it detects a stale terminal from outside it;
- it offers a reversible fix.

`where.exe` gave a confidently wrong first match in 32 of 88 cases. PowerToys Environment Variables was **not installed or compared**. PowerShell 7 is not installed here and is **not supported** yet; its rules may differ.

**Real case on this PC.** Python 3.12 is installed, and the registry user PATH lists it before `WindowsApps`. An already-open terminal still ran the Store stub `WindowsApps\python.exe`, because its PATH predated the install. With that terminal's PATH pasted, the app reported:
- "This shell's PATH is out of date: 6 folders were added…";
- the App Execution Alias note;
- "In a new terminal, …\Python312\python.EXE would run instead."

A real `cmd` started with the registry PATH confirmed Python312 first.

**App drive (UI Automation).** The cases above, plus `sort` in PowerShell (an alias of Sort-Object, with how to run `sort.exe`) and `dir` in cmd (built in). 0 unnamed buttons, text boxes or combo boxes.

`foundry check path-lens`: 0 warnings, 37/37 tests (27 new: measured resolution rules, stale terminal, Store alias and system-PATH explanations, the copy-only proposal, and rejecting paths and command lines). The PowerShell 5.1 alias and function table was recorded from a clean `-NoProfile` session (153 aliases, 51 functions without a hyphen).

Not done: PowerShell 7, PowerToys comparison, timed user tasks, localization of the new strings, and a user-PATH write with undo (the fix is copy-only).