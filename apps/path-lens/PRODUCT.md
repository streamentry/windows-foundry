# Path Lens

Status: prototype; no signed installer or release approval.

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