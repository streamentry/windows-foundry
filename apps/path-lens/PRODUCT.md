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
