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

## Command resolver measured against the real shells (2026-12-17)
`PathLens.Core/Resolution.cs` predicts what **cmd** and **Windows PowerShell 5.1** run for a bare name, in the open terminal and in a new one, without running anything. It is wired into the window (see "Window" below).

**How the shells resolve a name** (probed on this PC, Windows 10.0.26300, PowerShell 5.1.26100):
- **cmd:** built-in commands (such as `ver`) first, then the current folder (unless `NoDefaultCurrentDirectoryInExePath` is set), then PATH in order. Inside a folder it uses PATHEXT order (`.exe` before `.cmd`). It strips quotes around a PATH entry and ignores `.ps1` files and files without an extension.
- **PowerShell 5.1:** aliases, functions and cmdlets first, then PATH in order; never the current folder. Inside a folder it tries `.ps1` first, then PATHEXT order, then a file named exactly as typed. A file with no extension found this way is **opened with its file association, not run** (the probe opened Notepad and an "Open with" dialog). It skips quoted PATH entries.
- **Both:** they skip entries with spaces around them and unexpanded `%VAR%` entries, resolve relative entries against the current folder, and give new processes the system PATH, then the user PATH.
- `where.exe` lists matches in one folder **alphabetically**, so its first line can name a file cmd will not run.

**What the app needs from the terminal:** PowerShell functions include module commands that differ per machine (for example Pester's `Setup` and `It`), and the app cannot see another process's environment. So the user pastes a short report from the affected terminal (`SessionReport`: one line for cmd using `set PATH`, one for PowerShell using `Get-Command -All`). Without it, a PowerShell answer is reported as **unknown**, not guessed. Network folders before the match, and relative entries without a known folder, are also unknown.

**Benchmark:** 33 seeded cases (17 cmd, 16 PowerShell), built by `tests/PathLens.Tests/Fixtures/resolution-cases.ps1`.
- Ground truth: cmd ran harmless stubs that print their own path; PowerShell was asked with `Get-Command`.
- The new-terminal cases use a simulated system and user PATH; the owner's PATH and registry were not changed.
- `ResolutionBenchmarkTests` replays them on every test run.

| | Correct | Unknown | Confidently wrong |
|---|---|---|---|
| Command Doctor resolver | **33/33** | 0 | **0** |
| `where` (cmd) / `Get-Command` (PowerShell) in the open terminal | 26/33 | – | 7 |

**The 7 native misses:**
- `where` names `tool.cmd` when cmd runs `tool.exe` (same folder);
- `where` ignores `NoDefaultCurrentDirectoryInExePath`;
- `where` misses a quoted PATH folder that cmd uses;
- `where` names a `ver.exe` file, but cmd runs its built-in `ver`;
- three cases where PATH changed after the terminal opened, so a new terminal runs something else (2 cmd, 1 PowerShell).

**Reading:**
- The brief's accuracy gate (≥ 95 % correct or explicit unknown, no false confident result, 30 cases) is **met on this fixture**.
- The advantage over native tools is **narrow**. In an open PowerShell, `Get-Command` was already right in every same-session case, so the gain is cmd's `where` pitfalls, new-terminal prediction and naming the cause (system before user PATH, Store alias, `.ps1` first, file opened rather than run).
- **Not shown yet:** that users diagnose faster. There is no timed study. Superiority is still a **hypothesis**.
- **Caveats:**
  - The rules were learned from probes similar to the cases, so a held-out case set is needed.
  - PowerShell 7 is not installed here and is untested.
  - cmd `doskey` macros are not visible to the report.
  - PowerToys Environment Variables was not compared: it edits PATH but does not say which file runs.

**Next:**
- A reversible user-PATH proposal from the diagnosis.
- Add held-out cases and PowerShell 7.
- Run a timed comparison against `where`/`Get-Command`.

## Window (2026-12-17)
- **Layout:** the command name and terminal come first, then an optional report box with a "Copy report command" button. Below that, two answers side by side, "In your open terminal" and "In a new terminal", each with what runs, why, and the route of every PATH stop (match, shadowed, no match, skipped, duplicate, not checked). A warning bar appears when the two answers differ. The old PATH cleanup proposal moved into an expander.
- **Text:** all of it lives in `Strings/en-US/Resources.resw` (75 strings). This is the app's first resource file; other locales are not started.
- **Checked in the real app (Debug x64):**
  - cmd, no report: predicted `python` in a new terminal → `...\Python312\python.exe` from user PATH. A cmd started with Windows' saved PATH confirmed it: `sys.executable` was the same file.
  - cmd, with a real report from a terminal whose PATH put a stub `python.exe` first: "this terminal" named the stub, "new terminal" named Python 3.12, and the stale-terminal warning showed both.
  - PowerShell, no report: "Unknown", with the reason.
- **Bug found and fixed:** a WinUI text box stores line breaks as a bare carriage return, so pasted reports were not recognized. There is now a regression test.
- **Not checked:** PowerShell with a pasted report in the real UI, Narrator, high contrast, DPI other than this screen's, keyboard-only use of the Check button, AOT build. The route is a text list, not yet the drawn line in DESIGN.md.

