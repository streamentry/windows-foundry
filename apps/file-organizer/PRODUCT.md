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

## Next competitive milestone (not implemented)
Baseline: File Juggler; DropIt; File Arbor.

Visual rules with sample matching; staged dry run with reasons and collisions; crash-recoverable write-ahead journal; reversible move; wait for stable downloads; optional local PDF text rules; explain every action.

Acceptance: 1000-file synthetic corpus with conflicts, junctions and crash injection: zero lost/overwritten files; 100% recoverable committed moves in supported cases; median rule setup <=3 min.

Free: Manual preview, rules, safe moves, undo and history. Pro hypothesis: Watched folders, advanced conditions, reusable document workflows.

Evidence: [portfolio strategy](../../docs/products/COMPETITIVE_STRATEGY.md). Current source remains a prototype; the above is not a completed feature list.

## V2 product target (supersedes previous generic differentiator; not implemented)

Turn an invoice inbox into a reconciled, reviewable monthly handoff, not just sorted folders.

Extract supplier/date/invoice ID/total with page evidence; group exact document duplicates and flag conflicting invoice identities; review only ambiguous items; simulate proposed names; journal approved same-volume moves; generate CSV reconciliation including skipped/unreadable items. Never infer missing values as facts; no automatic deletion or accounting advice.

Benchmark: Synthetic 300-document corpus, mixed date/currency conventions, scans, duplicate IDs and malformed PDF; >=99% precision among auto-proposed required fields, all ambiguities routed to review, zero lost/overwritten files, crash recovery tested at each journal boundary. Compare optimized File Juggler/File Arbor plus spreadsheet. Gate 30% less end-to-end review time.

Free manual review, manifest, undo and local export; test $29.99 for watched inboxes and reusable vendor templates; no paid safety.

Full research: [Invoice Inbox](../../docs/products/briefs/05-file-organizer.md). No promotion of prototype status until real evidence.


## Additional functional slice
Added read-only labeled UTF-8 invoice review, explicit line evidence, ambiguity/duplicate identity flags. Not PDF/OCR, CSV reconciliation or crash-safe moves. Windows/test/benchmark evidence remains pending.
