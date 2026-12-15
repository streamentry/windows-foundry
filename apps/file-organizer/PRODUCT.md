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

Precision-first rules. Each sends the field to review instead of guessing:
- Numeric dates where both parts are 12 or less (03/04/2026), unless the user picks Day first or Month first.
- "1,234" when the currency may have three decimals or is unknown.
- A bare "$" or "¥".
- Two different totals (for example total and amount due after a partial payment).
- Negative amounts, and any document that says "credit note", "credit memo" or "refund".
- Suppliers without a label.
- OCR-specific, each measured:
  - a currency taken only from a symbol (Windows OCR read £ as E or €);
  - a split number ("$1 ,040.83");
  - a total without decimals in a currency with minor units (OCR dropped ",81");
  - a leading zero ("£930.01" read as "030.01");
  - an ID followed by a fragment ("A1 6-7375");
  - a subtotal plus tax that does not equal the total.
- Every PDF or image is read in **two OCR passes** (300 and 200 dpi). A field is proposed only if both passes read the identical value.

New in the reconciliation:
- It flags the same invoice ID, date and total arriving as different files (for example the emailed PDF and a scan of it).
- A result is discarded if the file's timestamp changes during reading. Content writes are blocked while the scan holds its read handle.
- The CSV evidence now includes page and source text, and adds a `same_invoice_other_file` column.

Evidence (Windows 11 Pro 26200 x64, Windows.Media.Ocr en-US):
- **Text-level synthetic corpus:** 300 documents across 8 layouts (US/UK/EU conventions, due/order dates, subtotals, VAT, ambiguous dates and amounts, credit notes, yen). 1,158 proposed fields, all correct; 0 false proposals; every ambiguous document routed to review. These cases are self-authored.
- **Real pipeline:** synthetic invoices written as real PDF files, plus 110 dpi PNG renders, read with the two-pass OCR. Across 15 font/size/seed sets: 1,871 fields proposed, 1,869 correct (99.89%), 0 false proposals, 0 unrouted ambiguous documents.
- **Final held-out set**, added after the last rule change and evaluated once: Helvetica 12, Times 9, Courier 11, Helvetica-BoldOblique 11 and Times-BoldItalic 10, 40 documents each. 100% precision in every set.
- **Recall (fields proposed out of fields that should be):** about 65–92% depending on font. Courier is lowest. Missed fields go to review; they are not guessed.
- **Speed:** about 0.86–1.25 s per one-page PDF for two passes; about 0.13–0.22 s per small PNG.

Negative results, kept as regression tests:
- A credit note's minus sign was stripped by label parsing, so the total was proposed as positive.
- Windows OCR turned "$1,040.83" into "$1 ,040.83", read as 1.00.
- Held-out fonts broke the first "100%" result: Times read "INV-" as "NV-", and Courier read "£930.01" as "030.01". The Helvetica-only score had been overfit.
- Two wrong values remain in earlier held-out sets: Helvetica-Oblique read "£1,907.57" as "21907.57" (that document has no subtotal row to cross-check), and Courier-Oblique misread one ID.
- The gate is ≥99% per set, and every set passes it. It is not a guarantee: every proposal is still shown as "Parsed; unverified" with its source row.

App drive (UIA, release x64 build, synthetic five-file inbox: 3 PDFs, 1 PNG scan of one of them, 1 .txt), 2 s end to end:
- 0 unnamed interactive controls.
- The credit note, the unlabeled supplier and the ambiguous `03/04/2026` go to review. Choosing "Day first" resolves that date to 2026-04-03.
- OCR read "1.190,00" as "1.190,OO". It surfaced as a review candidate and was never proposed.
- The PDF and its scan were flagged "same invoice in another file" once the flag also used single-pass candidates. The first app run missed this because only one OCR pass read the scan's ID; that is now a regression test.

Not done or not verified:
- Real supplier invoices (only synthetic fixtures so far).
- Rotated, skewed or noisy phone scans.
- Non-English OCR languages.
- Multi-column table totals that OCR splits across rows.
- Supplier names without labels.
- Per-item approval and journaled renaming.
- Timed comparison with File Juggler or File Arbor plus a spreadsheet: not installed, and needs owner approval to download.
- Observation of five bookkeepers.

Status remains prototype.