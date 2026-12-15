# File Organizer

Status: prototype; no signed installer or release approval.

Preview where loose files will go, then move only approved recognized file types into category folders.

## Acceptance
- User enters a selected non-root folder; scan top-level files only. Skip hidden, system, reparse and unrecognized files.
- Preview source, category and conflicts; explicit confirmation before moving. Never overwrite; reject reparse category directories; check size/time against snapshot before each move. Keep per-file failures visible.
- No background monitoring, recursive moves, deletions, registry access or network. Manual fixed rules only.
- Limitations: this initial prototype assumes an ordinary user-owned folder and no adversarial concurrent filesystem changes. The original direct-move path is replaced by a local write-ahead journal; see Recovery milestone below. Do not ship until installed Windows recovery, junction and interruption tests are complete.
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


## Recovery milestone (source implemented)
- Every supported generic category move now persists a SHA-256 fingerprint, original path information and intended destination in app-local storage before moving. Journal-write failure stops the batch. Refuse a new batch when the latest was interrupted; explicit recovery is required.
- Inspect/recover the latest batch for the chosen folder, across app restarts. Revalidate paths and hashes; restore only an unchanged destination with an empty original path. Conflicting, missing, modified and unreadable files remain untouched. Never overwrite. Empty category directories remain.
- Journal history is retained, but the UI only selects the latest batch. No automatic old-batch replay; do not claim complete history UI. Journal includes private filenames/paths, not document contents; local storage only. User must choose the same source folder for recovery.
- Scope: local fixed-drive non-root folders; ordinary process interruption, not adversarial concurrent replacement, disk failure or proven power-loss atomicity. Hashing and renaming are not a single atomic identity operation. Real NTFS tests, access-denied cases, crash/process-kill test, full disk handling and large file responsiveness remain release blockers.
- Regression test source covers intent-before-move and move-before-completion interruption, repeated undo, interruption after restore, occupied original, same-size changed destination, wrong batch ID, corrupt journal and a multi-file batch. Simulated exceptions are not equivalent to process-kill/power-loss evidence.
- Invoice Inbox remains the product target. The generic move engine is a prerequisite, not invoice filing. Next: bounded PDF text and explicit OCR review, exact hashes, reconciliation CSV, per-item approval and invoice-specific naming using the journal; no paid recovery or safety.


## Invoice reconciliation milestone (source implemented)
- Read-only scan of all top-level files (maximum 300; over-limit batches rejected rather than truncated). Fingerprint supported text/PDF/image files with SHA-256 plus byte length; identify repeated fingerprints separately from conflicting supplier/invoice identities. No automatic deletion, deduplication, invoice approval or totals.
- Parse only explicitly labeled, bounded UTF-8 text. Include unreadable, unsupported, malformed and over-budget files as review rows. PDF/image text and OCR are not implemented; fingerprints only. Snapshot is not a live file guarantee.
- Review-needed rows appear first. Explicit local CSV export includes each file, snapshot time, proposed fields, source line evidence, fingerprints and reasons; no source folder path column. Quoting and leading formula neutralization reduce spreadsheet injection risk; still treat output as unverified review data. Export only a new CSV, never overwrite or alter input.
- Limits: local fixed-drive folder, no recursion, 64 MiB/file and 512 MiB attempted read budget. Skip linked, offline, hidden/system inputs. No hostile concurrent replacement or power-loss guarantee. CSV output may contain private document information; destination is explicitly chosen.
- Tests authored for byte copies vs conflicting identities, incomplete rows, unsupported/malformed/oversized inputs, over-limit batches, empty folder, cancellation, CSV escaping and overwrite refusal. Actual CI, spreadsheet interoperability and Windows installed UX remain unverified.
- Next: verify this milestone, then add bounded page-level PDF text extraction and explicit local OCR. Follow with review approvals and invoice-specific journaled naming; collect real bookkeeper feedback before broad automation.


## Invoice Inbox: local PDF and scan reading (2026-12-15)

What it does: "Invoice review" now reads PDFs (up to 5 pages) and scanned images (PNG, JPEG, TIFF, BMP) locally. It uses only built-in Windows components: `Windows.Data.Pdf` renders each page and `Windows.Media.Ocr` recognises it. No third-party parser is used and nothing is uploaded. Recognised labels (invoice number/#, invoice date/date of issue, total/amount due/grand total, currency, supplier/vendor/seller) yield Invoice ID, Date (ISO), Currency and Total, with page, row and the source row text as evidence.

**Nothing read by OCR is accepted automatically.** Each PDF or scan is read in two OCR passes (300 and 200 dpi). Values that both passes agree on, and that no rule objects to, are **pre-filled** for the user to confirm, shown with the source row. Text files (`.txt`) can still be proposed directly.

Precision rules that route a field to review rather than pre-fill it:
- Numeric dates where both parts are 12 or less (03/04/2026), unless the user picks Day first or Month first.
- "1,234" when the currency may have three decimals or is unknown.
- A bare "$" or "¥".
- Two different totals.
- Negative amounts, and credit or refund documents.
- Suppliers without a label.
- OCR-specific, each measured:
  - a currency taken only from a symbol;
  - a split number;
  - a total without decimals;
  - a leading zero;
  - a split ID;
  - a subtotal plus tax that does not equal the total;
  - passes that disagree.
- OCR invoice IDs and supplier names have no structure that can be validated, so they are always shown as "confirm".

Reconciliation:
- It flags the same invoice ID, date and total arriving as different files (for example a PDF and a scan of it), using pre-filled candidates.
- A result is discarded if the file changes while it is read.
- The CSV evidence includes page and source text, and adds a `same_invoice_other_file` column.

### Evidence (Windows 11 Pro 26200 x64, Windows.Media.Ocr en-US)
- **Text-level synthetic corpus:** 300 documents across 8 layouts. 1,158/1,158 proposed fields correct, 0 false proposals, every ambiguous document routed. These cases are self-authored.
- **Real OCR pipeline:** synthetic invoices written as real PDF files, plus 110 dpi PNG renders. 18 font/size/seed sets on this PC.
  - Of the structurally validated fields (date, currency, total) that both passes agreed on, **1,304 of 1,310 pre-filled values were correct (99.54%)**.
  - 6 were wrong. One total was misread ("£1,907.57" → "21907.57", Helvetica-Oblique 10). On the fresh held-out Courier-Bold 10 set, 5 totals were pre-filled where the truth is "review": OCR lost the rows that the credit-note or conflicting-total rules depend on.
  - With pre-fill these 6 are values the user corrects, not silent errors.
- The test gate asserts that **no OCR value is ever accepted** and that ambiguous documents carry their reason. A per-set pre-fill accuracy floor of 85% only guards against a broken OCR path.
- **Speed:** about 0.8–1.2 s per one-page PDF for two passes on this PC; about 0.3–0.4 s on the GitHub runner.

### Negative results (kept as regression tests or recorded)
- A credit note's minus sign was stripped by label parsing.
- Windows OCR turned "$1,040.83" into "$1 ,040.83", read as 1.00.
- The first single-font "100%" was overfit: held-out Times and Courier exposed `NV-` IDs and `030.01` totals.
- **The ≥99% auto-proposal gate was withdrawn.**
  - It held on every set on this PC.
  - The GitHub Windows Server runner's OCR build read `A81-3813` as `ABI-3813` and "Litware Consulting" as "Li tware Consul ting" in both passes.
  - After a policy change made in response, a fresh held-out font scored 91.5%.
  - Two-pass agreement on one engine does not catch systematic misreads, so OCR values became confirmations.
- The cost is recall: scans now always need a confirmation step. That step is not yet timed with users.

App drive (UIA, release x64 build, synthetic five-file inbox: 3 PDFs, 1 PNG scan of one of them, 1 .txt), 2 s end to end:
- 0 unnamed interactive controls.
- The credit note, the unlabeled supplier and the ambiguous `03/04/2026` go to review. "Day first" resolves that date.
- OCR read "1.190,00" as "1.190,OO"; it stayed a candidate.
- The PDF and its scan are flagged "same invoice in another file". The first run missed this because only one pass read the scan's ID; now covered by a regression test.
- This drive ran before the pre-fill change.

Not done or not verified:
- Real supplier invoices.
- Rotated, skewed or noisy phone scans.
- Non-English OCR languages.
- Multi-column table totals.
- A one-click confirm UI for pre-filled values; journaled renaming.
- Timed comparison with File Juggler or File Arbor plus a spreadsheet: not installed, and needs owner approval to download.
- Observation of five bookkeepers.

Status remains prototype.
