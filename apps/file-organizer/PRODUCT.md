# File Organizer

Status: prototype; no signed installer or release approval.

Preview where loose files will go, then move only approved recognized file types into category folders.

## Acceptance
- User enters a selected non-root folder; scan top-level files only. Skip hidden, system, reparse and unrecognized files.
- Preview source, category and conflicts; explicit confirmation before moving. Never overwrite; reject reparse category directories; check size/time against snapshot before each move. Keep per-file failures visible.
- No background monitoring, recursive moves, deletions, registry access or network. Manual fixed rules only.
- Limitations: this initial prototype assumes an ordinary user-owned folder and no adversarial concurrent filesystem changes. It does not provide durable undo/journal yet; require a manual move-back plan for real data and do not ship until undo/history and Windows junction tests are complete.
- Paid hypothesis: custom rule builder and automation; preview, conflict safety and undo remain free.

## Release evidence
Pending Windows x64/ARM64 build and real UI, Narrator, DPI, AOT, icon, localization, installer, signing, updates and customer validation. Unit test source exists; execution must be verified in CI. No telemetry, account, backend, entitlement, or public release.
