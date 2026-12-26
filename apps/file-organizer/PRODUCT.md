# File Organizer

Status: prototype; no signed installer or release approval.

Preview where loose files will go, then move only approved recognized file types into category folders.

## Acceptance
- User enters a selected non-root folder; scan top-level files only. Skip hidden, system, reparse and unrecognized files.
- Preview source, category and conflicts; explicit confirmation before moving. Never overwrite; reject reparse category directories; check size/time against snapshot before each move. Keep per-file failures visible.
- No background monitoring, recursive moves, deletions or registry access, and no network use beyond anonymous usage statistics (off in Settings). Manual fixed rules only.
- Limitations: this initial prototype assumes an ordinary user-owned folder and no adversarial concurrent filesystem changes. The original direct-move path is replaced by a local write-ahead journal; see Recovery milestone below. Do not ship until installed Windows recovery, junction and interruption tests are complete.
- Paid hypothesis: custom rule builder and automation; preview, conflict safety and undo remain free.

## Release evidence
Pending Windows x64/ARM64 build and real UI, Narrator, DPI, AOT, icon, localization, installer, signing, updates and customer validation. Unit test source exists; execution must be verified in CI. No account, entitlement or public release, and no backend beyond anonymous usage statistics (on by default, off in Settings).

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

What it does: "Invoice review" now reads PDFs (up to 5 pages) and scanned images (PNG, JPEG, TIFF, BMP) locally. It uses only built-in Windows components: `Windows.Data.Pdf` renders each page and `Windows.Media.Ocr` recognises it. No third-party parser is used and documents are never uploaded. Recognised labels (invoice number/#, invoice date/date of issue, total/amount due/grand total, currency, supplier/vendor/seller) yield Invoice ID, Date (ISO), Currency and Total, with page, row and the source row text as evidence.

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
- Timed comparison with File Juggler or File Arbor plus a spreadsheet: not installed, and needs owner approval to download.
- Observation of five bookkeepers.

Status remains prototype.

## Invoice Inbox: confirm, file and hand off (2026-12-15)

What it does: after "Invoice review", each file opens in a confirm form next to the list. The form shows supplier, invoice ID, date (YYYY-MM-DD), currency and total, pre-filled from the document's evidence, with the source rows and review reasons underneath.
- **Confirm and next** (Enter) validates the values and opens the next unconfirmed invoice. An invalid value is named and focused.
- **Skip (do not file)** leaves a file, or withdraws its confirmation.
- Pre-fill tidies a candidate total such as "-45.00 EUR" to "-45.00" and fills an empty currency from it. A grouped "1.190,00" or two different totals are left for the user. Nothing is filed until the user confirms it.
- **File confirmed** shows every rename before anything happens. Each confirmed file becomes `Filed\YYYY-MM\YYYY-MM-DD Supplier InvoiceID.ext` (characters that are invalid in file names are replaced). The move goes through the existing write-ahead journal:
  - an intent is recorded before each move;
  - files are hash-checked;
  - nothing is overwritten;
  - **Undo batches** restores the original names. Repeating it steps back through earlier batches, newest first (up to 50); an older batch cannot be undone while a newer one still has files to restore. Each file is restored only if its SHA-256 still matches and its original path is free; nothing is overwritten.

  The journal's new optional rename target is additive: journals written before it still read as category moves. A tampered target outside `Filed\YYYY-MM\` is refused (test).
- Held back, with the reason shown:
  - invalid values;
  - a file that changed after it was read (SHA-256);
  - a name already filed;
  - two confirmed files that would get the same name apart from the extension, usually the same invoice twice (for example a PDF and its scan).
- **Export handoff CSV**: one row per file of the batch, as FILED, CONFIRMED_NOT_FILED or NOT_CONFIRMED. Each row has the confirmed values, whether they were confirmed as read or edited, the filed name, SHA-256, and why it was not filed or confirmed. It is written as a new file. Formulas are neutralised, but plain negative totals stay numeric.

### Evidence
- Core tests 67/67:
  - validation (dates, ISO currency, signed decimal totals);
  - safe names;
  - filing through the journal and undo;
  - hold-backs (same invoice twice, changed file, taken name, invalid date);
  - a tampered journal target that is never followed;
  - pre-fill tidying that never invents values;
  - handoff rows, formula neutralisation and negative totals.
- `foundry check file-organizer`: 0 warnings; WindowsTests 19/19 (OCR suite unchanged).
- **UI Automation drive of the release x64 build.** Synthetic 5-file inbox: 3 PDFs, a PNG scan of one of them, and a .txt.
  - Accessibility: 0 unnamed interactive controls.
  - Pre-fill: **21 of 25 fields correct**. The 4 corrections were 3 unlabeled suppliers, which are never guessed, and 1 currency.
  - **72 keystrokes to confirm all five, versus 267 to type every value** (field lengths plus Tab and Enter). This is a keystroke count on one small synthetic inbox, not a timed user study.
  - Filing: 3 filed; the PDF/scan pair was held back as the same invoice. After skipping the scan, the PDF was filed in a second batch.
  - The handoff listed all 5 files with correct statuses.
  - Undo batches restored the second batch's file; undoing again restored the three files of the first batch; a third press reported nothing left to restore. (Before this change only the latest batch could be undone.)
- **Negative results from the drive** (all fixed, with tests):
  - The held-back count was doubled ("4" for 2 files).
  - A file filed in a later batch repeated the earlier batch's conflict note in the handoff.
  - A credit note's total was written as `'-45.00`, which a spreadsheet reads as text.

### Not done or not verified
- The Enter-key accelerator was not exercised: the drive's window was not in the foreground, so the button was invoked instead.
- Recovery of anything older than the latest batch.
- Real invoices.
- A timed comparison with File Juggler or File Arbor plus a spreadsheet.
- Bookkeeper observation.

## Invoice Inbox: supplier memory (2026-12-18)
Suppliers whose name is only letterhead are never guessed from the document, so they had to be typed on every invoice. That was 3 of the 4 corrections in the five-file drive.

**How it works.** The document's sender details are read as keys:
- email addresses;
- website domains;
- tax/VAT IDs (VAT, Tax ID, TIN, ABN, EIN, GST, USt-IdNr, UID);
- IBANs.

The buyer's block is left out: a row starting "Bill to", "Ship to", "Sold to", "Invoice to" or "Deliver to", or "Customer:", "Client:" or "Recipient:", plus the three rows after it. For scans, a key counts only if both OCR passes read it identically.

When the user confirms an invoice, the confirmed supplier is stored against those keys. The memory is a local tab-separated file in `%LOCALAPPDATA%\WindowsFoundry\file-organizer\supplier-memory.tsv`, written through a temporary file and capped at 5,000 keys. It is never uploaded.

The next document gets a pre-filled supplier only when every sender key on it is known and all point to the same supplier. A key ever confirmed with two different suppliers, such as the buyer's own VAT number printed outside the buyer block, is marked shared and ignored from then on. The source panel says why the supplier was suggested ("…because you confirmed it before for billing@northwind.example; confirm."). It is still only a pre-fill: nothing is filed until the user confirms it.

**Benchmark** (`SupplierMemoryTests`, synthetic, generator written with this change): 240 invoices in session order from 12 recurring suppliers, all with letterhead-only names, read through the real extractor.
- The sender details vary:
  - email, website, VAT and IBAN;
  - two freelancers on the same mail provider with different addresses;
  - one supplier with no sender details;
  - one that changes its billing address half-way;
  - the buyer's own VAT number printed outside the buyer block on half of the invoices.
- Results:
  - supplier pre-filled correctly 209 of 240 times;
  - **0 wrong suggestions**;
  - 31 not pre-filled: first invoices, the supplier with no details, and the changed address;
  - supplier characters typed fell from 4,227 to 425 (90% fewer).

**Negative result found by the tests.** The first buyer-block rule matched "customer" anywhere in a row, so `accounts@customer.example` kept extending the block and hid the supplier's IBAN further down. It now needs the label at the start of the row, with a colon for "Customer", "Client" or "Recipient", and does not re-trigger inside a block (regression test).

**Known risk, by design.** Before a buyer key has been seen with two suppliers, an invoice whose only sender detail is that key would get the first supplier pre-filled (covered by a test that documents it). In the benchmark this did not happen, because suppliers with their own details are not suggested while any detail is unknown.

**Checks.** Core tests 76/76 (9 new); WindowsTests 19/19; `foundry check file-organizer` 0 warnings.

**Window drive (2026-12-18, Release x64, UI Automation, two launches).** Synthetic PDFs read through Windows OCR (two passes).
- Launch 1, empty memory: `northwind-march.pdf` (letterhead-only supplier, email and VAT number) showed an empty supplier. The supplier was typed and the invoice confirmed. The memory file then held both keys.
- Launch 2, a fresh process on a new inbox:
  - `northwind-april.pdf` (same sender details) opened with "Northwind Traders Ltd" pre-filled. The source panel read "suggested because you confirmed it before for billing@northwind.example, GB123456789; confirm."
  - `wideworld-april.pdf` (unknown sender) stayed empty.
- Found and fixed: the panel also showed "not labeled… enter it during review" next to the suggestion. That line is now hidden when memory supplies the supplier.
- The drive backed up and restored any existing memory file.

**Not verified.**
- Real invoices.
- A way to view or clear the memory in the app. Today the file can be deleted by hand.

## Invoice Inbox: rotated scans (2026-12-18)
Synthetic test (`RotatedScanTests`): 12 invoices rendered as 150 dpi scans and saved as JPEGs, turned 90°, 180° or 270°. Each turn was tried two ways: with the pixels rotated, and with the pixels turned plus an EXIF orientation tag (as camera photos store it). Measured on this PC's Windows OCR (en-US).

| | Upright | EXIF-tagged turns | Rotated pixels, before | Rotated pixels, after |
|---|---|---|---|---|
| Values pre-filled correctly | 26/26 | 26/26 at each angle | **0** at each angle | 26/26 at each angle |

- **Negative result:** Windows OCR does not turn a sideways or upside-down page. A rotated scan gave no field at all, so every value had to be typed.
- **Fix:** if the upright read finds fewer than two distinct invoice label words (invoice, date, total, VAT, due …, plus a few German, French, Italian and Spanish ones), the reader tries the other three turns and keeps the one with the most labels. Ties keep the upright read. Both OCR passes do this on their own, so they still have to agree.
- **Cost:** rotated scans take about 2.3× longer, because up to four reads are made. Upright documents take the same path as before.
- **Regression:** upright documents are unchanged. The 18 OCR sets still give 1,304/1,310 correct pre-filled values, the same as recorded.
- **Not verified:**
  - real phone photos (skew, curl, shadows);
  - pages turned by a small angle;
  - pages with almost no label words. A non-invoice page stays upright, and nothing is ever accepted without confirmation.

## Localization, stage 1: window text (2026-12-18)
All text owned by the window (title, buttons, field labels, list rows, dialogs, status lines, evidence lines and accessible names; 95 keys) now comes from `src/FileOrganizer.App/Strings/en-US/Resources.resw`, with translator comments on every key that has placeholders or must keep a format (YYYY-MM-DD, ISO currency codes, the dot-decimal example). Counts use the current culture's number format; singular and plural titles are separate keys. `Strings/qps-ploc` is the QA pseudo-locale, not a shipped language.

Verified on this PC (Windows 11, x64) with the Native AOT build (`foundry.py publish file-organizer --rid win-x64 --version 0.1.1`, synthetic inbox):
- English: the full UI Automation drive passed (review, confirm, file, skip, refile, handoff CSV, two undos restoring every file), exit 0, with the same values as before the change.
- `FOUNDRY_UI_LANGUAGE=qps-ploc`: every string the window owns switched to the pseudo-locale.

Stage 2 (same day): the core's 55 review reasons and filing problems are now keyed templates in `FileOrganizer.Core/ReviewText.cs`. The core still produces the identical English text (all 76 earlier core tests unchanged), because its rules match on prefixes such as "Total:" and the handoff CSV is an English audit record; the window maps each message back to its key and arguments and shows the `Review*` resource, with field names translated and nested reasons translated recursively. Tests: every template round-trips, the most specific template wins over "Total: {0}", unknown text is left alone, messages produced by real extraction runs are all in the catalog, and the English resources must equal the templates (81/81). A value that itself contains a template separator such as " / " can be split at the wrong point; the line still shows every character. Re-verified on the 0.1.2 AOT build: English drive exit 0 with the same results; under qps-ploc every review reason switched too.

Stage 3 (same day): the core's 47 error messages (folder checks, journal and recovery guards, file limits, Windows document text) and 4 recovery details joined the same catalog, and recovery states are shown as words ("Moved; can be restored") rather than enum names. Still English: the handoff CSV notes (by decision, for now) and messages from Windows or .NET themselves. WinUI's own "More options" follows Windows. No real translation yet; supported locales: en-US only. Not checked: ARM64, MSIX, right-to-left, CJK, text clipping at 200% scale.

## Draft locales: de-DE, ar-SA, ja-JP (2026-12-18) — UNREVIEWED AI DRAFTS
UI resources for German, Arabic and Japanese (204 keys each) were drafted by an AI model (Claude Sonnet) from the en-US source and its translator comments; three German sentences that named buttons ungrammatically were corrected afterwards. **No native speaker has reviewed them.** They do not count as supported locales until a native review and the matching Store listing text exist. Open questions for reviewers, from the drafting notes: the product name (German keeps "File Organizer", Arabic and Japanese translate it), the term for "file" as in filing (ablegen / أرشفة / 整理), Arabic number agreement with counts (StatusPreview, StatusMoved, FileDialogTitle*), and Japanese has no singular/plural split.

Right-to-left: the root grid takes `Root.FlowDirection` from resources (RightToLeft in ar-SA) and every dialog copies it. Checked in the real Native AOT x64 UI (0.1.4/0.1.5, synthetic inbox, window captured with PrintWindow): German and Japanese render without overlapping or clipped labels at 100% scale; Arabic mirrors the layout (heading, labels, command bar, confirm panel). That check found a real defect: long list rows in Arabic were clipped at the start, hiding the file name. Rows now trim with an ellipsis at the end of the line in every language (accessible names keep the full text); the English drive still passes (exit 0, same results). Remaining: mixed Arabic/Latin rows start with the Latin file name, so the bidi order of the first row reads unevenly; 200% scale (not changed on this PC: it is a Windows display setting) and the Store listing text are not checked. An Arabic dialog (Export CSV) was captured on 0.1.5: title, text and path box align right and the buttons mirror. The listing text waits on one owner decision: the Store name (the window and tracker say "File Organizer", the design system and research say "Invoice Inbox"), which sets the title, primary search phrase and every localized title.


## Store review request (2026-12-19)
Trigger (completion event): a saved invoice handoff CSV, the end of the monthly job. The app asks Windows for the Microsoft Store's own rating dialog (`StoreContext.RequestRateAndReviewAppAsync`, initialized with the main window) only when all of these hold:
- at least 3 saved handoffs on at least 3 distinct local days since the last attempt;
- no earlier attempt in this app version, and at least 120 days since the last attempt;
- the window has been idle for 4 seconds after the save: no batch running, no dialog or flyout open. Starting another command first cancels the request and spends nothing.

The attempt is written to disk before the Store call (`ReviewBudget.TryReserve`), so a dismissal, failure, an offline PC or an invisible prompt is never retried. After an attempt the counters restart, so the next one needs fresh qualifying sessions after both limits expire. The state file `%LOCALAPPDATA%\WindowsFoundry\file-organizer\review-budget.txt` stores only day count, last counted day, completion count, last attempt date and version. It is written under an exclusive handle, so two windows cannot both reserve, and an unreadable file fails closed (treated as an attempt today). Never during moves, filing, recovery, dialogs or errors; no custom rating dialog, screening, rewards or notifications.

Channel exception: only Store-signed MSIX installs (`Package.SignatureKind == Store`) ask. Direct downloads (Velopack, unpackaged) and test-signed packages record nothing and never call the API; they have no Store listing to rate. No in-app feedback link yet.

Verified: 11 unit tests (`ReviewBudgetTests`): fresh install, one-day repeats, three distinct days, duplicate events, being busy when the app could ask, update before 120 days, same version after a year, clock moved backwards, corrupt state, file contents, concurrent windows. App builds; Native AOT x64 0.1.6 publishes and passes its launch check. **Not verified:** the real Store dialog. It needs a Store-signed install, which needs the Partner Center account. Not verified on ARM64.

## Draft locales: 31 languages (2026-12-19) — UNREVIEWED AI DRAFTS
UI resources now exist for 31 locales including en-US: ar-SA, cs-CZ, da-DK, de-DE, el-GR, en-US, es-ES, es-MX, fi-FI, fr-FR, he-IL, hi-IN, hu-HU, id-ID, it-IT, ja-JP, ko-KR, nb-NO, nl-NL, pl-PL, pt-BR, pt-PT, ro-RO, ru-RU, sv-SE, th-TH, tr-TR, uk-UA, vi-VN, zh-CN, zh-TW (plus the qps-ploc QA pseudo-locale). The 27 new ones were drafted by an AI model (Claude Sonnet) from the en-US source and its translator comments. **No native speaker has reviewed any of them, so none counts as a supported locale yet.** No Store listing text exists for any locale; it waits on the Store name decision.

Choices to review:
- The product name stays "File Organizer" in every new locale until the Store name is decided. The "Filed" folder name stays literal because the code creates it.
- Counts inside sentences use count-neutral wording in languages with several plural forms (pl, cs, ru, uk and others), because the resources only have one/other keys.
- The example path keeps the real folder name `Downloads`; only the user name part may be localized.
- es-MX is close to a copy of es-ES (Enter/ingrese only) and needs its own review. pt-BR uses "fatura", not "nota fiscal".
- Terms each drafter was unsure of: "handoff", "batch" (undo batches), "file" as a verb, "journal", "fingerprint" (hash), "held back", and the day-first/month-first options.

Checks: new `LocaleResourceTests` (63 tests) checks that at least 31 languages ship, every locale has exactly the en-US keys and the same `{n}` placeholders, no empty value, every value formats without throwing, and the reading direction matches the script (RightToLeft for ar and he). de-DE and ja-JP gained the missing `Root.FlowDirection` key. In the Native AOT x64 0.1.6 build, captured at this PC's scale: he-IL mirrors the layout like ar-SA; hi-IN, th-TH and el-GR render without clipped labels, and in hi-IN two commands move into the overflow menu. Not checked: the other 23 new locales in the real UI, 200% scale, dialogs and list rows in the new locales.

## Junction, permission and file-in-use cases on real NTFS (2026-12-19)
New `NtfsEdgeCaseTests` (10 tests, in `FileOrganizer.WindowsTests`) run the move journal against real NTFS junctions, deny ACLs and open file handles instead of simulated exceptions. All 10 passed locally on Windows 11 (x64, .NET 10 Release, standard user, fixed NTFS drive in %TEMP%), together with the other 26 Windows tests and the 155 core tests.

What they show:
- A category folder that is a junction is marked as a conflict in the preview; the move is refused, and nothing is written into the junction's target. The same holds when the junction appears between preview and move.
- A folder chosen through a junction is rejected for preview and for recovery.
- A source the user cannot read is skipped with a per-file message; the batch finishes, so the next batch is not blocked.
- A source that cannot be renamed (deny Delete on the file and Delete-child on its folder) stays in place; recovery reports "original present"; after access returns it moves normally.
- A source that another app holds open without delete sharing, as many PDF viewers do, is skipped and moves on the next run.
- A category folder that denies creating files leaves the source in place.
- When undo is blocked (permissions or the moved file is open), the file stays at its destination and recovery keeps offering it (`CanRestore` 1); undo succeeds after access returns.
- A read-only file moves and is restored with its read-only attribute.

Design note found while writing them: a batch's `finished` marker means the apply completed, not that undo finished; recovery state comes from the per-file checks.

Not covered: disk full, cloud placeholders (OneDrive Files On-Demand), network or removable drives (refused by design), and the installed app's UI messages for these cases. Release checklist item 2.3 stays open for disk full and cloud placeholders. Process-kill tests at each journal boundary (item 2.2) were simulated only at the time; see the process-kill section below.

## Cloud placeholders (OneDrive Files On-Demand) (2026-12-19)
Bug found and fixed: a file whose content is not on this PC (attribute Offline, RECALL_ON_OPEN or RECALL_ON_DATA_ACCESS) was planned in the category preview, hashed before the move and on undo, and hashed by the filing plan. Windows usually hides a cloud placeholder's reparse point from ordinary apps, so the existing reparse-point exclusion did not catch it. Reading such a file downloads it, or fails without a connection. Only the reconciliation scan already skipped Offline files, and it did not check the two recall attributes.

Now one check (`Organizer.IsNotLocal`) is used by the preview, the move journal (before a move and before undo), the filing plan, the reconciliation scan and the text intake. Such a file is never read, hashed or moved:
- Preview leaves it out.
- If it goes online-only between preview and move, the move is refused with a per-file message; the batch finishes.
- If a moved file goes online-only before undo, recovery reports it as needs review and undo leaves it in place; once it is back on this PC, undo works. Trade-off: renaming a placeholder back would be safe without reading it, but undo verifies the file's hash first, so it waits rather than downloading.
- The filing plan reports it as "Skipped linked, hidden, system or offline file." (existing string, all 31 locales) instead of hashing it.

Evidence: new `CloudPlaceholderTests` (13 tests: 8 attribute cases, 5 behaviour cases on real NTFS with the Offline attribute set) pass locally on Windows 11 x64, .NET 10, standard user. Without the fix, 4 of the 5 behaviour tests fail (the reconciliation one already passed). The full Windows test project passed 48 of 49 in the first run; the one failure was a wrong assertion in the new reconciliation test (it counted the fixture's other file), since corrected.

Not covered in this section: a real OneDrive or other cloud-provider placeholder. Real Cloud Files placeholders, seen from the app's process, are tested from 2026-12-26 (next section); the OneDrive client itself, the installed app's UI for these cases and disk full remain open under release checklist 2.3.

## Real cloud placeholders seen by the app (2026-12-26)
Checklist 2.3 asked for a real placeholder, not an attribute set by hand. This run used the Windows Cloud Files API (the mechanism OneDrive uses; no OneDrive account, no OneDrive client) to create one in a test sync root, and checked the app from its own process. New tests: `tests/FileOrganizer.WindowsTests/CloudFilesPlaceholderTests.cs` (7 tests; `CloudPlaceholderTests` gains one hidden-file test). Local run on a Windows 11 build 26300 developer PC, 3 of 3 runs of the 21 cloud and placeholder tests, about 1 s each. Not run on CI yet.

How the test works:
- A test sync root is registered in a temporary folder with population disabled on the root (`CF_REGISTER_FLAG_DISABLE_ON_DEMAND_POPULATION_ON_ROOT`; without it a listing inside the root waited for the provider, which does not answer population requests). Online-only placeholders are created in it.
- Every request for a placeholder's content (FETCH_DATA) is counted and never answered, so a read stalls. A check that reads a placeholder therefore fails by its one-minute timeout, and the count shows it.
- The app's checks run in the test-only child process `FileOrganizer.KillHarness` (`view` commands), not in the process that owns the sync root. The owner process sees more attributes than an ordinary app does (see below).
- A control test counts a read made by another process, so a count of zero means something.

Results, seen by the app's own process (.NET 10):
- A real placeholder reports RECALL_ON_DATA_ACCESS and ARCHIVE. It does not report Offline or its reparse point. `Organizer.IsNotLocal` is true, so the recall flags are the check that applies to real placeholders. This confirms the 2026-12-19 fix for the app's process.
- Preview lists the local files and leaves the placeholders out. Filing and reconciliation skip a placeholder with "Skipped linked, hidden, system or offline file." and do not read it. A move refuses a file that became a placeholder after Preview. Undo leaves a moved file that became a placeholder in place and reports it as needs review. In every check no content request reached the sync root.
- Fix found on the way: a hidden, system or linked file in the filing plan was reported as "The file is no longer in the folder." (its existence check ran after the excluded-attribute check). `InvoiceFiling.Plan` now reports it as skipped. Test `HiddenFileInTheFilingPlanIsSkippedNotReportedAsGone` failed before the fix and passes after it. Only missing files and folders are now "no longer in the folder".
- Mutation check (temporary edits, restored and rebuilt afterwards): with the not-local check removed from Preview, the preview test fails; with it removed from the filing plan, the filing test stalls on a read and fails by timeout.

Attributes depend on the process (read this before quoting an attribute):
- The process that owns a sync root sees Offline, the reparse point (tag 0x9000101A) and sparse as well as the recall flag. The app's runtime does not.
- PowerShell 5.1 (.NET Framework) shows the reparse point and Offline to other processes, so PowerShell output is not evidence of what the app sees.
- The OneDrive folder on this PC (`%OneDrive%`) is a cloud reparse point (tag 0x9000701A) in PowerShell, which shows `ReadOnly, Directory, Archive, ReparsePoint`. The app's runtime reads the same folder as `ReadOnly, Directory, Archive` (raw 0x31), and `Organizer.Preview` on the folder returned without an error. Its entry in the parent listing does show the reparse point. A temporary probe made this check (no file was read; its file names were listed in memory and not printed or stored); the probe was removed. This is not a test of OneDrive files: no OneDrive file was previewed, moved or read.

Not covered, so checklist 2.3 stays open for them: the OneDrive client itself (its folder population and its own online-only files, which needs an owner check: make one file online-only in a OneDrive folder and run Preview on that folder); a Store-signed package; ARM64 and CI (not run there yet); a physical PC.

## Process kill at each journal boundary (2026-12-19)
New `ProcessKillTests` (10 tests, in `FileOrganizer.WindowsTests`) replace simulated exceptions with a real kill. A test-only child process, `tests/FileOrganizer.KillHarness` (never shipped), runs the real move journal on a real NTFS folder with three files and pauses at every journal boundary. The test terminates it from outside at the chosen boundary (`Process.Kill`, which calls TerminateProcess, so no `finally` block or flush runs in the child). Recovery then runs in the test process, which is a different process, as after a restart.

Kill points: after each of the three intent writes, after each of the three moves (the last one is before the batch's `finished` marker), and after each of the three restores during undo. For every kill point the test checks:
- each file is at exactly one of its two paths with its original content (none lost, duplicated or changed);
- a fresh journal opens the same store, so the killed process left no lock behind;
- recovery reports the batch as interrupted, lists one entry per written intent, offers exactly the moved files, and marks nothing as needs review;
- a new batch is refused until the interrupted one is reviewed;
- undo restores every file, finishes the batch, and a second undo changes nothing; a new batch then files everything normally.

Result: all 10 pass locally (Windows 11 x64, .NET 10 Release, standard user, fixed NTFS drive in %TEMP%), with the other 49 Windows tests. Mutation check: when the intent write is removed from `MoveJournal.Apply`, 9 of the 10 fail (the harness self-check still passes). No app code change was needed.

Not covered, so release checklist item 2.2 stays open: the installed app (MSIX or Velopack) killed from Task Manager while its UI runs a batch; a kill inside `File.Move` or between an intent's temporary write and its rename (no boundary exists there; recovery ignores the temporary `.pending` file); power loss and disk write caching.

## Real app killed mid-batch through its window (2026-12-20)
New drive script `tests/ui/kill-mid-batch.ps1` drives the published Native AOT exe (`foundry.py publish file-organizer --rid win-x64`, version 0.1.7 from main at 2e0a06c) through UI Automation on a synthetic inbox of plain text files, and terminates the process from outside (`Stop-Process -Force`, which calls TerminateProcess, as Task Manager's End task does):
1. Preview, Move, confirm; kill once 40% of the files are filed.
2. Relaunch; Undo batches must say the batch is interrupted with exactly the filed files recoverable and none to review. Confirm the undo; kill once half of them are back.
3. Relaunch; Undo batches must offer exactly the files still filed; the undo then finishes.
4. A new batch must be accepted, file every file, and undo completely; no unfinished batch is left in the journal.
After every step each file must be at exactly one of its two paths with its original SHA-256, and no other file may appear. The script reads only buttons, dialogs, the file system and the numbers in the status line, so it does not depend on the UI language. It removes only the journal folder of its own temporary inbox, and only after a pass.

Result: 3 of 3 runs pass (Windows 11 Pro 10.0.26300 x64, standard user, en-US UI, fixed NTFS drive in %TEMP%). Kill points: 605 of 1,500 filed then 286 left filed during undo; 1,213 of 3,000 then 597; 1,204 of 3,000 then 580. Mutation check: with the intent write removed from `MoveJournal.Apply` in a separate build, the run fails at step 2 (611 files filed, 0 offered for undo).

Not covered, so release checklist item 2.2 stays open: an installed package (MSIX or Velopack; this was the unpackaged published exe, which ships the same binary), ARM64, a kill during invoice filing (`Filed\YYYY-MM` renaming, same journal), power loss and disk write caching. The run is local only; it needs an interactive desktop and is not in CI.

## Outbound traffic during launch, use and recovery (2026-12-20)
New drive script `tests/ui/outbound-traffic.ps1` drives the published Native AOT exe (`foundry.py publish file-organizer --rid win-x64`, version 0.1.8 from main at dbb20fc, built without telemetry values) through its window and records every TCP connection and UDP endpoint owned by the app's process. A watcher thread reads the Windows IP Helper tables (`GetExtendedTcpTable`/`GetExtendedUdpTable`, IPv4 and IPv6); it needs no admin rights. Flow: launch; read, confirm and file 6 to 18 synthetic text invoices into `Filed\YYYY-MM`; save the handoff CSV and the reconciliation CSV; close; relaunch and undo the filing; close; relaunch, preview, move and undo; close; relaunch, Undo batches with nothing left, 10 s idle, close. Windows are closed as a user does (`CloseMainWindow`), so shutdown work is watched too. Every file must end at its original path with its original SHA-256.

Result: 4 of 4 runs pass with **no socket opened by the app** (Windows 11 Pro 10.0.26300 x64, standard user, en-US UI; measured mean poll interval 16.4 ms). A first run failed on a wrong wait in the script itself (filing renames each invoice), fixed before these runs. Each run first passes a positive control: the watcher must see both ends of a 200 ms loopback connection opened by the script.

Control: the same source built with telemetry pointed at the unreachable test address `https://192.0.2.1` and a random key (environment `development`) fails the check twice, naming 4 `SYN_SENT` connections to 192.0.2.1:443, one per launch, about 3 s after start. With `-AllowRemote 192.0.2.1` the same build passes, so the allow list accepts exactly the named addresses. The control's local telemetry queue was deleted afterwards.

What this shows: the build that has no telemetry values contacts nothing during launch, invoice filing, CSV export, recovery, restart and idle. A release build is configured with telemetry and is expected to connect only to the telemetry endpoint; run the script with `-AllowRemote` set to that endpoint's addresses on the release candidate.

Not covered, so release checklist item 3 stays open: networking blocked before launch (item 3.1: blocking outbound traffic for a process needs a firewall rule, which needs admin; an owner step on a clean machine), the signed or installed package, ARM64, PDF and scanned invoices (OCR is local, but this run read text files only), the Store review request (it runs only in Store-signed installs and contacts the Store by design), DNS lookups (made by the Windows DNS Client service, not attributed to the app), and connections shorter than one poll interval. The run is local only; it needs an interactive desktop and is not in CI.

## Real app killed during invoice filing (2026-12-20)
New drive script `tests/ui/kill-mid-filing.ps1` covers the invoice path of the same journal: each confirmed invoice is renamed to `Filed\YYYY-MM\YYYY-MM-DD Supplier InvoiceID.ext`, so source and destination names differ and the month folder is new. It drives the published Native AOT exe (`foundry.py publish file-organizer --rid win-x64 --version 0.1.7`, from main at 2472d7c) through UI Automation on 250 synthetic plain-text invoices (one supplier, November 2026, every field labeled) and kills it with `Stop-Process -Force` (TerminateProcess):
1. Invoices; confirm all 250 as pre-filled; File invoices, confirm; kill once 40% are filed.
2. Relaunch; Undo batches must say the batch is interrupted with exactly the filed invoices recoverable and none to review; the batch must not be marked finished. Confirm the undo; kill once half are back.
3. Relaunch; Undo batches must offer exactly the invoices still filed; the undo then finishes.
4. Read, confirm and file all 250 again; Undo batches must offer all 250 and restore every one; no unfinished batch is left in the journal.
After every step each invoice must be at exactly one of its two paths (original name or filed name) with its original SHA-256, and no other file may appear. The script reads only buttons, dialogs, the file system and the numbers in the status line. It restores `supplier-memory.tsv` if a run changed it and records whether it did (unchanged in every run).

Result: 3 of 3 runs pass (Windows 11 Pro 10.0.26300 x64, standard user, en-US UI, fixed NTFS drive in %TEMP%). Kill points: 107 of 250 filed then 29 left filed during undo; 104 then 22; 105 then 29. Mutation check: with the intent write removed from `MoveJournal.Apply` in a separate build, the run fails at step 2 (122 invoices filed, 0 offered for undo). No app code change; no bug found.

Found while writing it: one invoice batch reads at most 300 documents (`InvoiceReconciliation.MaxFiles`, by design); a 400-invoice first draft of the script failed for that reason, so the script now refuses more than 300.

Not covered, so release checklist item 2.2 stays open: an installed package (MSIX or Velopack; this was the unpackaged published exe), ARM64, PDF and scanned invoices (same journal, different reader), power loss and disk write caching. The run is local only; it needs an interactive desktop and is not in CI.

## Keyboard-only core task (2026-12-20)
New drive script `tests/ui/keyboard-only.ps1` does the core invoice task with real key presses only (SendInput: Tab, Shift+Tab, Enter, Escape, Ctrl+A and typed text). UI Automation only reads which control has focus, the status line and whether a control is enabled; no button is invoked through it. On a synthetic inbox of four plain-text invoices, one with no supplier label, it checks:
1. The Tab order is a closed loop with no trap, and Shift+Tab visits the same stops. Every stop has a name, is enabled and is on screen. Start screen: Settings > Folder > Numeric dates > Invoice review > Preview > Undo batches. One PNG per stop is saved so a person can check that the focus rectangle is visible.
2. After typing the folder and pressing Enter on Invoice review, focus is in the confirm form.
3. Each invoice is confirmed with Enter, and the missing supplier is typed first. After each Enter, focus stays in the form.
4. File confirmed: Escape closes the dialog and files nothing. Tab to File, then Enter, files all four.
5. Undo batches: Tab to the undo button, then Enter, restores all four.
6. In Settings, focus enters the flyout and reaches the privacy link, and Escape returns it to Settings. Neither the switch nor the link is activated.

After every key press, focus must be inside the app on a named control. After filing and after the undo, every invoice is checked by path and SHA-256.

**Two real keyboard defects found and fixed** (`MainWindow.xaml.cs`):
- After Invoice review, focus jumped to the Settings button. The pressed button is disabled while the batch is read, and WinUI moved focus to the first focusable control. The status line says "confirm each with Enter", but Enter then opened Settings. Now, after a batch is read and after each confirm or skip, focus moves to the first empty field or else to Confirm and next (`FocusForm`). The move is queued after layout and checked. A first version without the check lost focus again whenever the user had used Shift+Tab before. The form no longer takes focus when the user arrows through the list, as it used to when the selected invoice had an empty field.
- Enter inside a form field did nothing: the TextBox swallowed it, so Confirm's Enter accelerator never fired. After typing a missing value, the documented Enter did not confirm. Enter in any of the five fields now confirms. The 2026-12-15 drive had recorded that the Enter accelerator was never exercised, and this is what was missed.

Result: 3 of 3 runs pass on the fixed build (`foundry.py publish file-organizer --rid win-x64 --version 0.1.12`, Native AOT; Windows 11 Pro 10.0.26300 x64, standard user, en-US UI, 100% scale, light theme), with 153 key presses each, about 75 of them typed text. The pre-fix build from main 76e343f fails at step 2 (focus on Settings). A build with only the focus fix fails at step 3: invoice 2 stays unconfirmed, and only invoice 1 is filed. `supplier-memory.tsv` was unchanged in every run. One focus capture was checked by eye: the focus rectangle on Invoice review is clearly visible.

Not fixed at the time, recorded (all three fixed later the same day; see the next section):
- After filing, focus sits on an element with no AutomationId (named), and it takes 13 Tabs to reach Undo batches.
- After an undo, focus jumps to Settings (the same disabled-while-busy cause).
- At launch, nothing has focus until the first Tab.

Not covered, so release checklist item 4 stays open: Narrator (speech order and announcements, not only names), high contrast, dark theme, 150% and 200% scale, other languages, PDF and scanned invoices, the Export and Handoff dialogs, and the usage switch, which is disabled in a build without telemetry values and so was not reachable by Tab. The script needs an unlocked desktop that nobody is using: it waits until the desktop has been idle for `-IdleSeconds`, and it refuses to send a key unless the app window is in front. It is local only and not in CI.

## Focus after launch, filing and undo (2026-12-20)
The three focus gaps recorded above are fixed in `MainWindow.xaml.cs`, and `tests/ui/keyboard-only.ps1` now asserts each one (it allows the app up to 2 seconds to move focus):
- At launch, focus is on Folder, the first thing to fill in. Before, nothing had focus until the first Tab.
- After filing, focus is on Save handoff, the next step; Undo batches is 3 or 4 Tabs away (13 before). Escape on the filing dialog returns focus to File invoices, so Enter reopens it.
- After an undo, and after cancelling it, focus is back on Undo batches instead of Settings.

One helper, `FocusWhenReady`, now moves focus for these cases and for the confirm form (`FocusForm`). It waits until any dialog or flyout has closed, because a closing dialog puts focus back where it was, and it checks that focus holds on two checks 25 ms apart. It gives up after about a second. If Save handoff is not focusable, for example in the command bar's overflow menu in a narrow window, it falls back to File invoices, then Undo batches. A first draft placed the focus call after the `finally` block, so the dialog-cancel path (`return` inside `try`) skipped it. The drive caught this at step 4, and the call now sits inside `finally`.

Result: 3 of 3 runs pass on the fixed build (`foundry.py publish file-organizer --rid win-x64 --version 0.1.24`, Native AOT; Windows 11 Pro 10.0.26300 x64, standard user, en-US UI, 100% scale, light theme), with 132 key presses each. The pre-fix build from main d47721f fails at the new launch check (focus on an unnamed pane). Every run of the drafts with the focus call after `finally` failed at the Escape check (focus on the last invoice row). Each run checks every invoice by path and SHA-256 after filing and after the undo. `foundry check file-organizer`: 155 core and 59 Windows tests pass.

Not covered: the same focus gap after Preview, Move, Export and Save handoff, which use the same disabled-while-busy buttons, is not fixed or driven yet. Also not covered: narrow windows, where Save handoff moves to the overflow menu (the fallback is untested), Narrator speech, high contrast, dark theme and 150% and 200% scale.

## Focus after Preview, Move, Export and Save handoff (2026-12-21)
The remaining focus gap recorded above is fixed in `MainWindow.xaml.cs` with the same `FocusWhenReady` helper; each case is in `finally`, so a cancelled dialog is covered too:
- After Preview, focus is on Move, the next step (Preview again when there is nothing to move).
- After a move, focus is on Undo batches; after cancelling the move dialog, back on Move.
- After saving or cancelling Save handoff and Reconciliation CSV (Export), focus returns to the pressed button. When the folder changed, Export is disabled and focus goes to Invoice review.

`tests/ui/keyboard-only.ps1` gains step 4b (Save handoff and Reconciliation CSV: Escape, then type a path outside the inbox and save, checking the CSV exists and the filed invoices are untouched) and step 7 (Preview, Move with Escape and then for real, undo; every file checked by path and SHA-256). It also gains `-Maximize`, on by default under GitHub Actions: the runner opens the window 754 px wide, Undo batches and the CSV commands sit in the overflow menu there, and the drive does not cover the overflow menu.

Result: the drive ran on GitHub's Windows runner through `ui-capture.yml` (Windows Server 10.0.26100, x64 Native AOT exe built by the workflow without telemetry values, window maximized, 96 dpi, light theme), because the local desktop was locked during this unattended run. Runs [50656264182](https://github.com/streamentry/windows-foundry/actions/runs/50656264182), [50658896924](https://github.com/streamentry/windows-foundry/actions/runs/50658896924) and [50659581730](https://github.com/streamentry/windows-foundry/actions/runs/50659581730) pass every check. Run [50659230109](https://github.com/streamentry/windows-foundry/actions/runs/50659230109) failed inside the Save handoff dialog: Save was not reached within 6 Tabs from the path box, after the Escape check on Save handoff had passed. In every passing run Save is 4 Tabs from the path box in the Save handoff dialog but 1 Tab in the Reconciliation CSV dialog, which is built by the same `AskForCsv` code. The extra stops are not yet identified (the drive now names the Tab stops when a target is not reached), so this is an open finding: focus may leave the dialog. A control run ([50658893946](https://github.com/streamentry/windows-foundry/actions/runs/50658893946)) with the pre-fix `MainWindow.xaml.cs` from main b8c7941 and the new drive fails at the first new check: Escape on the Save handoff dialog left focus on the last invoice row. A first CI run without `-Maximize` failed at step 1 because Undo batches was in the overflow menu. The local x64 build (`foundry.py publish file-organizer --rid win-x64 --version 0.1.25`) builds and passes the launch check, but the local drive could not run: the desktop was locked and the script refused to send keys (as designed). `foundry check file-organizer`: 155 core and 59 Windows tests pass. `foundry validate`: 19 apps.

Not covered: the overflow menu in a narrow window (the fallback order is untested), Narrator speech, high contrast, dark theme, 150% and 200% scale. The local Windows 11 desktop run is still to repeat when the desktop is unlocked and idle.

## Save handoff dialog Tab stops explained (2026-12-21)

The open finding above, Save 4 Tabs from the path box in the Save handoff dialog but 1 in Reconciliation CSV, was a timing fault in the drive, not extra stops in the app. With the stops now logged, the 3 extra stops were the path box itself: the Tabs were sent while the typed path was still arriving, so focus read as the box, and the queued Tabs then cycled path box, Save, Cancel and ended on Save. The Save handoff path is the first long text typed in a run and took 581 to 887 ms to land; `Send-FoundryText` waits only 150 ms. The run that failed at 6 Tabs is consistent with the same cycle.

Fix (test only, no app change): `keyboard-only.ps1` waits until the focused box holds the whole typed path (`Wait-Typed`) before pressing Tab, and now requires Save to be exactly 1 Tab from the path box in both dialogs. It logs the Tab stops to the path box and to Save, and how long the text took to arrive.

Result: 4 of 4 runs on GitHub's Windows runner through `ui-capture.yml` pass every check, with Save 1 Tab from the path box in both dialogs (runs [50680929108](https://github.com/streamentry/windows-foundry/actions/runs/50680929108), [50681207927](https://github.com/streamentry/windows-foundry/actions/runs/50681207927), [50681510614](https://github.com/streamentry/windows-foundry/actions/runs/50681510614), [50681833573](https://github.com/streamentry/windows-foundry/actions/runs/50681833573)). Path arrival: Save handoff 581 to 887 ms, Reconciliation CSV 2 to 129 ms. Before the wait, run [50680561879](https://github.com/streamentry/windows-foundry/actions/runs/50680561879) logged the stops as path box, path box, path box, Save. Same environment and caveats as the section above. The local desktop was locked during this unattended run, so the drive did not run locally.

Still open from item 4: the overflow menu in a narrow window, Narrator speech, high contrast, dark theme, 150% and 200% scale, and the local Windows 11 run. Other text typed by the drive (Folder, the missing supplier) still uses the fixed 150 ms wait; it has not failed, but `Wait-Typed` is the fix if it does.

## Light, dark and high contrast (2026-12-21)

`tests/ui/themes.ps1` opens the published x64 Native AOT app with four invoices read (list filled, confirm form open, window maximized) in three modes and checks each from the real window image:
- Light and Dark: sets the per-user app theme; the window must follow it (median luminance above 0.75 in Light, below 0.25 in Dark).
- High contrast: turns on Windows high contrast (SPI_SETHIGHCONTRAST, per user, no admin), reads the system colors it set, and requires the window to be drawn in those colors. A pixel passes when it is near a system color or a blend of two (anti-aliased text). A filled area (a 3×3 block of one color) must be a system color itself, so a pale fixed tint cannot pass as a blend of white and gray. Limit: 0.5% of pixels for each rule.
- Every mode: no interactive control without an accessible name.

It switches a Windows display setting while it runs, so it refuses to run outside GitHub Actions unless `-AllowSystemChanges` is given, and restores the theme and high contrast setting it found.

Result on GitHub's Windows runner (`ui-capture.yml`, 96 dpi, en-US): runs 50707700794 and 50708110784 (blend rule only) and 50708608133 (final script, both rules) pass every check. Light median luminance 1.0, Dark 0.0. In high contrast, Windows applied its black scheme (yellow title bar); 0.014% of pixels are off-palette, all of them the app icon in the title bar (the icon's own greens, expected), and filled off-palette areas are 0.0003%. 0 unnamed controls in each mode. The app uses only system theme resources (no fixed colors in XAML or code), which this confirms in the built app.

Control: a branch that only adds `Background="#E6F5EC"` (the design's light tint) to the root grid fails the drive. Dark fails at median luminance 0.945; high contrast fails the filled-area rule at 52.8% (run 50708611166, final script). The first version of the script, with only the blend rule, passed that tint in high contrast (run 50708119068); the filled-area rule was added because of it. The control branch was deleted afterwards.

Found here and fixed on 2026-12-21 (see [Confirm form opens at its title](#confirm-form-opens-at-its-title-2026-12-21)): in every mode the confirm form opened scrolled down, so its title (`Invoice 1 of 4`) and the first line of the help text are cut off at the top of the panel at 720 px height. Focus on the first field brings that field into view, past the heading. Next step: scroll the panel to the top when it opens and then focus the field, and assert the title is on screen.

Not covered: 150% and 200% scale (the runner's display is fixed at 96 dpi; changing it needs a sign-out or an undocumented API), the other three high contrast themes, Narrator speech, the overflow menu in a narrow window, and a Windows 11 PC (the local desktop was locked during this run).

## High contrast schemes (2026-12-25)

`tests/ui/themes.ps1` now checks all four Windows high contrast schemes, not only High Contrast Black: High Contrast Black, High Contrast White, High Contrast #1 and High Contrast #2. In each scheme the checks are the ones from 2026-12-21: the window is drawn only in system colors (blend and filled-area rules), every control has an accessible name, and the confirm form shows its title and all five fields with focus in the form. Light (median luminance 1.0) and Dark (0.0) are unchanged.

A scheme must be the one asked for. Before the window checks, the drive compares the window and window text system colors with the `Window` and `WindowText` values in that scheme's own theme file (`%WINDIR%\Resources\Ease of Access Themes\hcblack.theme`, `hcwhite.theme`, `hc1.theme`, `hc2.theme`), so a silent fallback to Black fails.

How the scheme is set took three runs on GitHub's Windows runner (`ui-capture.yml`, published x64 exe):
- [51700371596](https://github.com/streamentry/windows-foundry/actions/runs/51700371596) (commit e8c5df8, failed): High Contrast Black applied. White, #1 and #2 kept Black's colors, so the scheme name passed in `lpszDefaultScheme` was ignored.
- [51701060167](https://github.com/streamentry/windows-foundry/actions/runs/51701060167) (commit c91e8bb, failed): the drive cleared the recorded `High Contrast Scheme` value before each scheme. Windows recorded "High Contrast Black" again and kept Black's colors.
- [51701658932](https://github.com/streamentry/windows-foundry/actions/runs/51701658932) (commit 32d8fde, passed: "PASS: light, dark and high contrast in 6 modes (all four schemes)"): The drive now turns high contrast off, writes both values, then turns it on. It tries both values cleared first, then both set to the scheme's name. In this run the cleared attempt applied High Contrast Black, the first scheme, and failed for the later ones, which the named attempt then applied (White, #1 and #2). Both values are restored afterwards; they were empty on the runner before the run. How Windows reads the two values is inferred from these runs and is not documented by Microsoft: it appears to read both when high contrast turns on, and to use the name in `lpszDefaultScheme` only while the values are empty and no scheme was applied earlier in the session.

Result of run 51701658932 (`themes.json` in the artifact `ui-capture-file-organizer`; Windows NT 10.0.26100.0, the windows-2025 runner image, AMD64, 96 dpi, en-US):

| Scheme | Colors after activation (window / window text) | Attempt that applied | Off-palette pixels | Filled off-palette areas |
| --- | --- | --- | --- | --- |
| High Contrast Black | #202020 / #FFFFFF, matches `hcblack.theme` | cleared | 0.014% | under 0.001% |
| High Contrast White | #FFFAEF / #3D3D3D, matches `hcwhite.theme` | name | 0.02% | under 0.001% |
| High Contrast #1 | #2D3236 / #FFFFFF, matches `hc1.theme` | name | 0% | under 0.001% |
| High Contrast #2 | #000000 / #FFFFFF, matches `hc2.theme` | name | 0.01% | under 0.001% |

The limit is still 0.5% of pixels and no filled off-palette area. The remaining off-palette pixels are the same greens as in the 2026-12-21 Black run, which were the app icon in the title bar there. Every mode had 0 unnamed controls, the title and all five fields on screen, and focus on Confirm.

Finding for owner review, not changed here: in the High Contrast Black, White and #1 captures the page background is black, while the controls take the scheme's own Window color. In High Contrast White the window shows dark text on cream panels over a black page (`themes/highcontrast-white.png` in the artifact). The text is readable, and the drive does not judge the page background. The app sets no page color (its XAML and code have no fixed colors), so the black comes from the framework's default page background. Whether the page should take the scheme's own background is a design decision for [DESIGN.md](DESIGN.md).

Not covered: Narrator speech order; 150% and 200% scale (the runner's display is fixed at 96 dpi); window sizes other than the 1040 × 736 capture under each scheme; a Windows 11 PC. The drive changes a per-user high contrast setting, so it was not run on this PC (it refuses to run outside GitHub Actions without `-AllowSystemChanges`). Locally, the edited script parsed with 0 errors under Windows PowerShell 5.1, its refusal path exits 1 and changes nothing, and its read-only helpers parsed the four theme files (Window and WindowText as expected) and read this PC's values (both empty).

## Confirm form opens at its title (2026-12-21)

Problem: with invoices read, the confirm form opened scrolled down at 720 px window height, so the invoice's title and the help text were cut off. Cause: focus goes to the first empty field or, when every value is pre-filled, to Confirm and next. Confirm sat at the bottom of the scrolling panel, below the help text and five fields; the panel is 417 px tall at 720 px, too short for all of it, so focusing Confirm scrolled the title away.

Fix (`MainWindow.xaml`, `MainWindow.xaml.cs`):
- Confirm and next and Skip are pinned below the scrolling area (`ConfirmScroll`), so focusing them never scrolls the form.
- The help text moved below the five fields, just above the source rows it refers to, so the title and all five values fit together at 720 px.
- Each newly selected invoice's form starts at its title, and once focus lands on a field (`FocusWhenReady` now calls back when focus holds) the form scrolls back to the title if that field still fits below it.

Drive: `tests/ui/themes.ps1` now also requires, in Light, Dark and high contrast, that the title and all five fields are fully inside the scrolling area and that focus is in the form.

Result on GitHub's Windows runner (`ui-capture.yml`, 96 dpi, 1024×720 window, en-US):
- Before the fix (origin/main app with the new drive), run [50734824369](https://github.com/streamentry/windows-foundry/actions/runs/50734824369): fails in all three modes, title not on screen, focus on Confirm.
- A first attempt that only scrolled back to the title after focus, run [50734819397](https://github.com/streamentry/windows-foundry/actions/runs/50734819397): still fails; the scroll-back correctly refused because Confirm and the title cannot both fit. That led to pinning the buttons.
- Buttons pinned, help text still above the fields, run [50735751999](https://github.com/streamentry/windows-foundry/actions/runs/50735751999): the title shows, but the window image shows the Total box below the fold. That led to moving the help text and adding the five-field check.
- Final: run [50736920182](https://github.com/streamentry/windows-foundry/actions/runs/50736920182) passes every check in all three modes (title shown, no hidden fields, focus on Confirm and next, theme checks unchanged). The keyboard-only drive (`tests/ui/keyboard-only.ps1`) also passes on the final build, run [50737326557](https://github.com/streamentry/windows-foundry/actions/runs/50737326557), so the new layout keeps the Tab order and focus checks.

Not covered: 150% and 200% scale and windows shorter than 720 px, where the fields scroll again (the buttons stay put); long localized labels; a Windows 11 PC (the local desktop was locked during this unattended run).

## Overflow menu in a narrow window (2026-12-21)

Problem: in a narrow window the command bar moves commands into its overflow ("See more") menu, where they leave the Tab order. `keyboard-only.ps1` runs maximized and did not cover this. At 683 px (half of a 1366 px laptop screen) Scan, Move and Undo batches are in the overflow; at 500 px also Save handoff and Reconciliation CSV. After Undo batches was used from the overflow menu, focus jumped to Folder at the top of the window: `FocusWhenReady` skipped the overflowed button because it cannot take focus while the menu is closed, and fell through to the next candidate.

Fix (`MainWindow.xaml`, `MainWindow.xaml.cs`): the command bar is named `Commands`, and `FocusWhenReady` maps a candidate that is in the overflow (`AppBarButton.IsInOverflow`) to the bar's More button. Focus now returns to the More button that holds the command, so Enter opens the menu again; after filing at 500 px it lands on More, where Save handoff (the next step) is.

Drive: `tests/ui/narrow-window.ps1` (real key presses; UI Automation only reads focus and state). For each width (683 and 500 px, 720 px tall) it records which commands are in the bar, then reads, confirms and files three invoices, saves the handoff CSV (Escape first), and undoes the batch, each through the bar or the overflow menu by keyboard, and checks where focus lands after each: the command itself when it is in the bar, otherwise the More button. It then walks the open menu with Down: every enabled overflowed command must be reached and named, and Escape must return focus to More.

Result on GitHub's Windows runner (`ui-capture.yml`, 96 dpi, en-US, x64 Native AOT exe without telemetry values):
- Before the fix (main app with the new drive), run [50769523821](https://github.com/streamentry/windows-foundry/actions/runs/50769523821): fails at 683 px, after Undo batches from the overflow menu focus is on Folder, not on More. (The first drive run, [50767600224](https://github.com/streamentry/windows-foundry/actions/runs/50767600224), failed on a drive fault: a command in the closed menu is not in the UI Automation tree.)
- After the fix, run [50771218155](https://github.com/streamentry/windows-foundry/actions/runs/50771218155) passes every check at both widths, and so does run [50773918278](https://github.com/streamentry/windows-foundry/actions/runs/50773918278) (2 of 2). The keyboard-only drive passes on the fixed build, run [50772578635](https://github.com/streamentry/windows-foundry/actions/runs/50772578635), so the change keeps the maximized focus checks. Local: `foundry check file-organizer` (155 core and 59 Windows tests pass), `foundry validate` (19 apps), `tools/tests` OK; the drive did not run locally (desktop locked).

Not covered: Narrator speech, 150% and 200% scale, long localized labels (more commands overflow, as in hi-IN), a Windows 11 PC (the local desktop was locked during this unattended run).

## Confirm form in de-DE at 720 px (2026-12-21; fixed 2026-12-22, see below)
`tests/ui/long-labels.ps1` launches the published x64 Native AOT app with `FOUNDRY_UI_LANGUAGE=de-DE`, resizes it to 720 x 720, reads four invoices and checks the form's geometry with UI Automation. Run [50808261132](https://github.com/streamentry/windows-foundry/actions/runs/50808261132) on GitHub's Windows runner (`ui-capture.yml`, 96 dpi): the drive passed (title and five fields inside the scrolling panel, Confirm and Skip below it, no unnamed controls).

The screenshot from the same run shows two defects that this geometry check did not catch, so item 4 stays open:
- The Skip button's label is cut off at the window's right edge ("Überspringen (nicht ab…").
- The Total box is partly covered by the pinned Confirm and Skip row; the scrolling panel does not hold the title and all five fields at this height.

The capture (`confirm-de-de-720.png`) is in the run's `ui-capture-file-organizer` artifact (14 days). Likely cause, not yet confirmed: the confirm column is narrower than the two pinned buttons side by side at de-DE label lengths, and the pinned row is a horizontal `StackPanel`.

Next (done 2026-12-22, see below): (1) lay the pinned buttons out so both fit the column at 720 px; (2) extend the drive with a pixel check on the window image so the screenshot defects fail CI; (3) repeat for hi-IN and at 1024 px.

## Confirm form in de-DE at 720 px fits (2026-12-22)
Problem, measured on the pre-fix capture of run [50808261132](https://github.com/streamentry/windows-foundry/actions/runs/50808261132) (720 x 720 window, de-DE, four invoices read):
- The form's column was 320 px wide. Confirm (159 px) and Skip (about 204 px) need about 367 px side by side, so Skip ran past the form's edge into the window's padding and its label was cut off.
- The title and the five fields need 362 px. The scrolling panel was 343 px, so the Total box was cut off at the panel's bottom edge. UI Automation reported that box at 40 of its 59 px, so the containment check passed.

Fix (`MainWindow.xaml`, `MainWindow.xaml.cs`, `DESIGN.md`):
- The confirm form takes 1.6 parts of the width beside the list's 1 (was 1 to 1). At 720 px the form is about 395 px wide and the list about 247 px.
- Spacing between the title and the five fields goes from 8 to 6 px, and root row spacing from 12 to 8 px. The title and five fields (352 px) now fit in the 359 px panel above Confirm and Skip.

Drive: `tests/ui/long-labels.ps1` now also fails when a field is shorter than the tallest one (cut off by the panel), when Confirm or Skip reaches the form's right edge, when the window PNG has ink in the last six columns of the form at the pinned row, or when it has ink in the six rows just above the field panel's bottom edge (a field's text or border). The PNG starts at the window's visible frame (DWM). Both pixel checks compare with the left padding on the same rows and fail above 40 of 255.

Control, offline: the pixel checks on the pre-fix PNG fail at three frame origins (pinned-row edge delta 228; field band delta 228; both of 255), and the height check finds the Total box at 40 of 59 px.

Result on GitHub's Windows runner (`ui-capture.yml`, 96 dpi, 720 x 720):
- [50859139872](https://github.com/streamentry/windows-foundry/actions/runs/50859139872) passes. Panel 381 to 740 px. The title and the five fields are each whole (59 px) and inside the panel. Confirm is at 450 to 609 px and Skip at 617 to 821 px, on one line inside the form's column. Pixel deltas 0.0 and 0.0; no unnamed controls. The window image shows the title, all five values (Total 1234.56) and both buttons with their full labels.
- The same build passes the regression drives: `themes.ps1` ([50859770454](https://github.com/streamentry/windows-foundry/actions/runs/50859770454): 1024 x 720, Light, Dark and high contrast; title shown, no hidden field, focus on the Confirm button), `keyboard-only.ps1` ([50860265749](https://github.com/streamentry/windows-foundry/actions/runs/50860265749)) and `narrow-window.ps1` ([50860943279](https://github.com/streamentry/windows-foundry/actions/runs/50860943279), 683 and 500 px). All exit 0.
- Local: `foundry validate` (19 apps), `tools/tests` (42 OK), `foundry check file-organizer` (155 core and 59 Windows tests pass; 0 build errors).

Not covered: hi-IN (its labels are longer; next run); a title that wraps to a second line, which would need about 27 px more and would scroll the Total box out of view at 720 px (not tested); Narrator; 150% and 200% scale; the other high contrast schemes; and windows narrower than about 650 px, where Skip is cut off again (at 500 px the form column is about 270 px). The confirm form's gate is 720 px. A Windows 11 PC was not used: the local desktop was locked.

## Confirm form with a long file name and seven languages at 720 px (2026-12-22)
Problem, measured. The confirm form's title is the invoice's file name, and no test had used a long one: every test invoice had a short name. Control run [50901067997](https://github.com/streamentry/windows-foundry/actions/runs/50901067997) (pre-fix build, en-US, first invoice named with 139 characters): the title wrapped to 107 px, pushed the fields down and left 4 of the Total box's 59 px visible, so the drive fails on it. The same run crashed in the other six languages: a control with no bounds reported an infinite rectangle. That drive fault is fixed (such a control is now a reported failure), so those languages were not measured on the pre-fix build.

Changes:
- The title is one line (`NoWrap`, trimmed with an ellipsis at the end, like the list rows). Its full name is the tooltip (`ToolTipService`) and the title's accessible name, which the drive checks.
- The form column takes 2 parts beside the list's 1 (was 1.6), and Confirm and Skip have 8 px side padding (was 11). Run [50901891111](https://github.com/streamentry/windows-foundry/actions/runs/50901891111) showed el-GR's Skip running past the form's right edge with its label cut off, at the old width.
- A wrapping Skip was ruled out, not tried: it adds about 18 px to the pinned row, and at 720 px most languages leave only 7 px between the Total box and the panel's bottom edge, so the Total box would scroll out of view.
- The drive no longer checks pixels just above the field panel's bottom edge. In en-US the scrolled help text runs under that edge and read as a field (228 of 255, run 50901891111). Fields are judged by geometry instead: each must be inside the panel and as tall as the tallest one.

Result, GitHub's Windows runner (`ui-capture.yml`, 96 dpi, 720 × 720, four synthetic text invoices):
- [`long-labels-locales.ps1`, run 50903279213](https://github.com/streamentry/windows-foundry/actions/runs/50903279213): passes in all seven languages, en-US, de-DE, el-GR, fr-FR, nl-NL, hi-IN and qps-ploc (the pseudo-locale). The title is 27 px tall (one line) in each. The Total box ends 7 px above the panel's edge in six languages and 25 px above it in en-US, where the status line takes two lines instead of three. Confirm and Skip are on one line in each language, inside the form column, with no pixel of the pinned row at its right edge.
- Regression drives on the same app code, run [50904035787](https://github.com/streamentry/windows-foundry/actions/runs/50904035787) (one job, through a temporary wrapper that is removed before merge): `themes.ps1` (light, dark and high contrast), `keyboard-only.ps1` (the core task with real key presses) and `narrow-window.ps1` (683 and 500 px) all pass, exit 0.

Local, this PC (2026-12-22): `foundry validate` passes (19 apps). `foundry check file-organizer`: 0 warnings and 0 errors; 155 core tests and 59 Windows tests pass (run on the final code). `foundry affected --base origin/main` lists all 19 apps, because `ideas/WORKLOG.md` is outside the app-scoped paths, so CI runs every app's shard as on earlier idea-loop PRs; the app's own changes are all under `apps/file-organizer/`.

Trade-offs, accepted for now (owner review):
- Two names that differ only at the end look alike in the title, as they do in the list. The start of the name is what shows. Showing the full name in the scrolling area would need a new localized label in every locale.
- Keyboard-only users cannot reach the tooltip, so they read the trimmed name unless Narrator is on. The tooltip is not in UI Automation, so the drive does not test it.

Not covered: Narrator speech order; 150% and 200% scale (the runner is fixed at 96 dpi); the other high contrast schemes; windows shorter than 720 px. At 683 px the form is about 413 px wide and el-GR's Confirm and Skip need about 418 px, so el-GR's Skip is expected to be cut off again (an estimate, not measured; the narrow-window drive covers keyboard flow at 683 and 500 px, not this geometry). Store: not submitted; the Partner Center status is not checked by this run (`docs/STORE_ACCOUNT_SETUP.md`, last checked 2026-12-18, still pending).

## Confirm form at 683 px (2026-12-22)
This supersedes the 683 px estimate above: it is now measured, and the layout changed. Release checklist item 4 gates the confirm form at 720 px. A half-screen snap on a 1366 px laptop is 683 px wide.

Problem, measured. Run [50946809725](https://github.com/streamentry/windows-foundry/actions/runs/50946809725) (pre-fix build, `long-labels-locales.ps1` at 683 px, GitHub's Windows runner, 96 dpi): el-GR's Confirm (180 px) and Skip (230 px, measured at 720 px) need 418 px side by side. At 683 px the confirm column is about 403 px wide, because the 2 : 1 split leaves that much, so Skip ran into the column's edge and its label was cut off (the edge pixel check measured 228 of 255). The other six languages passed at 683 px, with pinned rows of 253 to 359 px. All seven passed at 720 px.

Change (`MainWindow.xaml.cs`, `UpdateConfirmMinWidth`):
- The confirm column takes 2 parts beside the list's 1, but at least 440 px, and the list keeps at least 160 px. The floor follows the window width (`Root.SizeChanged`) and is 0 while the form is hidden. Wider windows keep the 2 : 1 split.
- `long-labels-locales.ps1` runs each language at 720 and 683 px (14 runs), so both widths are gated.
- DESIGN.md states the rule.

Result, GitHub's runner. Run [50947919254](https://github.com/streamentry/windows-foundry/actions/runs/50947919254) on commit 2fd01f1, one job through the temporary `ci-regression-wrapper.ps1`, which runs the four drives below in order: exit 0 in 167.7 s.
- `long-labels-locales.ps1`: passes at 720 and 683 px in all seven languages (14 of 14). At 683 px el-GR's pinned row is 418 px and sits inside the form column (edge pixel delta 0.0). The title, all five fields and the Total box are inside the panel in every run.
- `narrow-window.ps1` (683 and 500 px), `themes.ps1` (light, dark and high contrast) and `keyboard-only.ps1` pass in the same job.
- Derived from the layout rules, not measured: at 683 px the list is about 163 px wide (was about 201 px), and at 720 px about 200 px (was about 213 px). At 683 px the 440 px floor leaves el-GR's pinned row about 22 px to spare.

Trade-offs, accepted for now (owner review):
- At 683 px the list gives up about 38 px, so file names in it are trimmed sooner. The two numbers to change are `ConfirmFormMinWidth` (440) and `ResultsMinWidth` (160).
- The drive did not measure the list's width when this was written. Since 2026-12-22 `long-labels.ps1` asserts at least 150 px and measures 163 px at 683 px ([Batch states and the results list at 683 px](#batch-states-and-the-results-list-at-683-px-2026-12-22)).

Not covered: windows narrower than about 658 px (estimate: el-GR's pinned row needs 418 px and the form gets the window width minus 240 px, so Skip is cut off again below that); 150% and 200% scale (the runner is fixed at 96 dpi; at 150% a 683 px physical window is about 455 DIPs, so Skip is cut off there too, an estimate); 40% text growth, the design system's layout rule (el-GR has about 22 px to spare at 683 px); Narrator speech order; the other high contrast schemes; windows shorter than 720 px.

Local, this PC (2026-12-22): `foundry validate` passes (19 apps). `foundry check file-organizer` on the final code: 0 warnings, 0 errors; 155 core and 59 Windows tests pass.

Store: not submitted. Partner Center enrollment is pending per docs/STORE_ACCOUNT_SETUP.md (last checked 2026-12-18; not verified live by this run).

## Batch states and the results list at 683 px (2026-12-22)
Release checklist item 4 asks for every state (empty, running, partial, failed, finished) captured from the real build. This section covers four of the five. "Empty" is the first-launch capture that `ui-capture` writes on every run. "Running" was captured on 2026-12-23 by the same drive ([below](#running-batch-state-2026-12-23)).

Drive: [tests/ui/batch-states.ps1](tests/ui/batch-states.ps1). Each state is a fresh launch in en-US on its own inbox of four text files. The drive scans, then moves through the real window (UI Automation invoke, no key presses):

| State | Status line (en-US) | Result rows | Files |
| --- | --- | --- | --- |
| finished | `4 moved; 0 skipped. Undo batches to inspect or undo.` | four "Moved to Documents" | four in `Documents` |
| partial | `3 moved; 1 skipped. Undo batches to inspect or undo.` | three "Moved to"; `invoice-2.txt` "Skipped:" with the Windows reason | three in `Documents`; `invoice-2.txt` in place |
| failed | `0 moved; 4 skipped. Undo batches to inspect or undo.` | four "Skipped:" | all four in place |
| error | `Cannot create '…\move-journal\<hash>' because a file or directory with the same name already exists. Review the last batch before continuing.` | the preview rows, unchanged | all four in place, no batch |

Partial holds `invoice-2.txt` open with no sharing, so the app's read of it fails and that file is skipped. Failed holds all four. Error puts a file where the inbox's journal folder has to be (`MoveJournal.Store`), so the batch never starts. For the three batches that started, the journal holds one batch marked finished, so none would open as "Interrupted batch" on the next launch. Every file is at exactly one of its two paths with its original SHA-256.

Result, GitHub's Windows runner: [run 50980081827](https://github.com/streamentry/windows-foundry/actions/runs/50980081827) on commit 55b2d3c. Exit 0 in 9.2 s; the drive log reads PASS for finished, partial, failed and error. The four PNGs and `batch-states.json` are in the run's `ui-capture-file-organizer` artifact under `file-organizer/batch-states/`.

What the captures show. These are findings for owner review; none is fixed in this change:
1. After a batch that moved nothing, the status still says "Undo batches to inspect or undo." The batch is recorded as finished with no files, so Undo batches opens an empty batch. Nothing is lost, but the advice is misleading. Fixing the wording needs a new localized string in all 31 locales.
2. In the error state the preview rows stay on the list, with arrows (`invoice-1.txt → Documents\invoice-1.txt`), under the error text. They read like moves still to come. Move is disabled until a new preview.
3. The error text is the .NET runtime's message, with the internal journal path and a hash. The app shows it unchanged (it is not a `ReviewText` template), so it stays English in other languages. A template would fix that and hide the path.
4. Long skip reasons are cut off with an ellipsis at the window's 886 px visible width. The file name and "Skipped:" stay visible.

Not covered: Narrator; 150% and 200% scale; the installed package; ARM64; and how often the error state happens in use (the drive forces it).

### Results list width
`long-labels.ps1` now asserts that the results list is at least 150 px wide beside the confirm form, so the form's 440 px minimum cannot squeeze the list below that. This turns the trade-off in the section above from a derived number into a test. `ResultsMinWidth` is 160 DIPs in `MainWindow.xaml.cs`.

Measured, GitHub's Windows runner ([run 50980628168](https://github.com/streamentry/windows-foundry/actions/runs/50980628168), commit 55b2d3c, 96 dpi): `long-labels-locales.ps1` passed all 14 runs (seven languages at 720 and 683 px). The results list is **163 px** wide at 683 px and **200 px** at 720 px, the same in every language, and the form keeps its 440 px minimum at both widths. The pre-fix widths were derived, not measured (about 201 px at 683 px and about 213 px at 720 px), so the trade-off at 683 px is about 38 px, as the section above estimated. The list keeps 13 px above the 150 px floor. Windows narrower than 683 px are not measured.

## Installed MSIX package killed mid-batch and mid-filing (2026-12-22)

The two kill drives also run against the test-flavor x64 MSIX that `msix-package.yml` installs on GitHub's Windows runner (Windows Server 2025, x64). `tools/msix-smoke.ps1 -Drive` runs them between the first launch and the in-place update; the update and uninstall steps are unchanged. Run it from a branch with:

```powershell
gh workflow run msix-package.yml --ref <branch> -f slug=file-organizer -f version=0.1.0 -f flavor=test -f drive=apps/file-organizer/tests/ui/kill-mid-batch.ps1,apps/file-organizer/tests/ui/kill-mid-filing.ps1
```

What the drives do differently on an installed package:
- The app starts through the package's activation (`shell:AppsFolder\WindowsFoundry.LocalTest.FileOrganizer_kg29vda0cvs3c!App`), so it runs with its package identity. `Start-FoundryApp -AppUserModelId` finds the process by the installed executable's path.
- Each launch is maximized (`Maximize-FoundryWindow`). On GitHub's runner a new window opens 754 px wide, where Move and Undo batches sit in the command bar's overflow menu (see `keyboard-only.ps1`).
- The journal folder is looked for under `%LOCALAPPDATA%\WindowsFoundry\file-organizer\move-journal` and under the package's `LocalCache` (`tests/ui/InvoiceJournal.psm1`). Each summary records the folder it found. The supplier memory is restored in each place, as before.
- The sandbox folder is in the user profile root, not under `%TEMP%` or `%LOCALAPPDATA%`.

Results (the x64 job of each run; the ARM64 job built its package and passed, but nothing was installed on ARM64):

| Run | Commit | Result |
| --- | --- | --- |
| [51021232269](https://github.com/streamentry/windows-foundry/actions/runs/51021232269) | 8cdf474 | Failed at the first Move of `kill-mid-batch.ps1`: `Element not found: Move`. The new window was 754 px wide and Move was in the overflow menu. Nothing had been moved or killed. Fixed by maximizing each launch. |
| [51023684763](https://github.com/streamentry/windows-foundry/actions/runs/51023684763) | e1b6013 | Pass, both drives |
| [51025659405](https://github.com/streamentry/windows-foundry/actions/runs/51025659405) | 1b58bf5 | Pass, both drives; journal location recorded |
| [51028018063](https://github.com/streamentry/windows-foundry/actions/runs/51028018063) | 1b58bf5 | Pass, both drives; journal location recorded |

In each passing run, the smoke test passed every step: both packages' signatures valid, install, launch and responsive after 2 s, the two drives, in-place update 0.1.0.0 to 0.1.1.0, relaunch and responsive, uninstall.

- `kill-mid-batch.ps1` (1,500 synthetic text files): killed after 600 to 601 files were filed. After relaunch the interrupted batch showed exactly those files recoverable and 0 to review. The undo was killed with 273 to 278 still filed; after relaunch it finished with all 1,500 back at their original paths and SHA-256 hashes. A second batch then filed 1,500 and undid them all.
- `kill-mid-filing.ps1` (250 synthetic invoices): killed after 101 to 102 invoices were filed into `Filed\2026-11`. The undo was killed with 19 to 39 still filed; after relaunch it finished with all 250 back at their original names. A second filing filed 250 and undid them all. The supplier memory was unchanged in every run.

Where the installed app keeps its journal (runs 51025659405 and 51028018063, both drives): the drive found the folder under `C:\Users\runneradmin\AppData\Local\Packages\WindowsFoundry.LocalTest.FileOrganizer_kg29vda0cvs3c\LocalCache\Local\WindowsFoundry\file-organizer\move-journal\<hash>`, not under the real `%LOCALAPPDATA%`. So the installed app's writes to `%LOCALAPPDATA%` were redirected into the package's `LocalCache` (MSIX file system virtualization). The unpackaged exe keeps its journal in the real `%LOCALAPPDATA%`. Run 51023684763 predates the field that records the folder, so its location is not recorded.

Windows App Certification Kit on the same test package (informational for the test flavor, as the workflow describes): overall PASS. Two optional tests failed, "General metadata correctness" and "Blocked executables". They were not analysed in this run.

Owner decision: an interrupted batch's undo history lives in the package's `LocalCache`. Whether uninstalling the package removes it was not checked (the smoke test uninstalls with `Remove-AppxPackage`, which deletes package data unless told to keep it). Decide whether that is acceptable for the Store build, or keep the journal outside the package.

Not covered, so release checklist item 2.2 stays open for ARM64: the installed ARM64 package (no ARM64 hardware or runner here); the Store-signed package and Store install path; the Velopack installer; disk full; power loss and disk write caching; PDF and scanned invoices. The test package is signed with a temporary CI certificate, is not Store-signed, is not uploadable, and the certificate is removed after the step. The runs use GitHub's runner (96 dpi, an administrator account), not a Windows 11 PC.

## Networking blocked before launch, installed x64 test package (2026-12-22)

Release checklist item 3.1 (ROADMAP, offline release checks: "Block outbound traffic before launch"). `tests/ui/networking-blocked.ps1` runs on the test-flavor x64 MSIX that `msix-package.yml` installs on GitHub's runner, through `tools/msix-smoke.ps1 -Drive`, between the first launch and the in-place update. It needs an administrator session to add firewall rules, which the runner has. Run it from a branch with:

```powershell
gh workflow run msix-package.yml --ref <branch> -f slug=file-organizer -f version=0.1.0 -f flavor=test -f drive=apps/file-organizer/tests/ui/networking-blocked.ps1
```

What the drive does:
- Positive control first. `System32\curl.exe` reaches `https://github.com` (exit 0), is stopped by an outbound Windows Firewall rule for its own path (exit 7, could not connect), and reaches it again once that rule is removed (exit 0). If any of the three fails, the run fails instead of reporting that the app worked offline.
- Before the app's first launch, an outbound block rule is created for the installed executable (`-Program`, all profiles). The drive checks that the rule names that executable; after the run it removes the rule and checks the removal.
- Four launches under that rule, through the app's window and package activation:
  1. Read and confirm 6 synthetic invoices, file them into `Filed\YYYY-MM`, save the handoff and reconciliation CSV files; close.
  2. Relaunch; undo the filing; close.
  3. Relaunch; Scan, Move, then undo; close.
  4. Relaunch; nothing left to restore; 10 s idle; close.
- Checks after the last launch: each of the 26 synthetic files (6 invoices and 20 notes) is back at its original path with its original SHA-256; the inbox holds no file other than those 26 and the CSV exports; the handoff CSV names all 6 suppliers.

Results:
- Passed in [run 51069832368](https://github.com/streamentry/windows-foundry/actions/runs/51069832368) (commit f864626, x64 job, Windows Server 2025 runner). The drive's summary: control exits 0, 7 and 0; the app rule named the installed executable; 6 of 6 suppliers in the handoff CSV; rule removed; app startup 812 ms. The smoke test passed every step: both signatures valid, install, launch and responsive after 2 s, this drive, in-place update 0.1.0.0 to 0.1.1.0, relaunch and responsive, uninstall. The journal was found under the package's `LocalCache`, as in the installed kill runs above. The ARM64 job built its package and passed; nothing was installed on ARM64.
- Failed in [run 51067994651](https://github.com/streamentry/windows-foundry/actions/runs/51067994651) (commit aa2209d), at the control: `Get-Command curl.exe` found two copies on the runner (System32 and Git's `ucrt64`), so the path joined both and the call failed. No rule had been created. Fixed by naming the System32 copy in full.
- On this PC, not elevated: the drive refuses to run without an elevated session, writes its summary with `result: failed`, leaves no firewall rule, and exits 1.

Limits: the block covers this executable's connections only, so the run shows that the invoice task completes with the app's network stopped, not which connections the app attempted. The drive does not watch sockets; `tests/ui/outbound-traffic.ps1` does that for the unpackaged exe (2026-12-20). The source has no update check: a search for Velopack, UpdateManager and CheckForUpdates finds only the manifest's packaging list and a comment in `StoreReview.cs`.

Not covered, so release checklist item 3 stays open: a standard user account under the block (the runner is an administrator); the signed or Store-signed package; ARM64; PDF and scanned invoices; real OneDrive placeholders; disk full.

## Networking blocked, standard user, published x64 exe (2026-12-24)

Release checklist item 3 (ROADMAP, offline release checks: "a standard user account under the block"). `tests/ui/networking-blocked-standard-user.ps1` is the drive that `ui-capture.yml` calls. It calls `tests/ui/networking-blocked.ps1 -StandardUser`, which runs the flow and checks of the 2026-12-22 installed-package drive, but with every launch made by a temporary local account that is not an administrator. Run it from a branch with:

```powershell
gh workflow run ui-capture.yml --ref <branch> -f slug=file-organizer -f drive=apps/file-organizer/tests/ui/networking-blocked-standard-user.ps1
```

What the standard-user variant adds to that drive:
- A local account `FoStd<8 hex>` with a random 24-character password, kept in memory and never printed. The drive checks that the account is not in the Administrators group, and it removes the account and its profile afterwards.
- The published exe folder is copied to `C:\ProgramData\FoundryNetworking-<tag>\app`, which the account can read. The firewall block names that copy. The sandbox (`...\work`), where the 6 invoices and 20 notes are, is one the account can modify.
- The control runs curl.exe as the account: `https://github.com` is reached (exit 0), stopped by a block rule for curl's path (exit 7), and reached again once the rule is removed (exit 0).
- Each launch starts with `Start-Process -Credential`, the account's TEMP, TMP, LOCALAPPDATA, APPDATA and USERPROFILE, and a check through WMI that the app process belongs to the account.
- After filing, the move journal must be in the account's own `%LOCALAPPDATA%` and must still be there after the window closes, because Undo batches needs it.

Result: passed in [run 51483155630](https://github.com/streamentry/windows-foundry/actions/runs/51483155630) (commit 5198d19, `ui-capture.yml`, published x64 exe, Windows Server 2025 runner, 96 dpi). The drive exited 0 in 46.3 s. From its `networking-blocked.json`:
- Control as the account: exits 0, 7 and 0.
- The app process ran as the account (`processUser`). The account's profile did not exist before the first launch (`profileBeforeFirstLaunch: false`), so the first launch was a cold start.
- After filing, the journal was under `C:\Users\FoStde1bc8b4d\AppData\Local\WindowsFoundry\file-organizer\move-journal\` (`journalAfterFiling`).
- Four launches under the block: the first filed 6 invoices and saved both CSV files; the second undid the filing; the third moved and then undid the 26 synthetic files; the fourth found nothing to restore. Every file was back at its original path with its original SHA-256, and the handoff CSV named all 6 suppliers.
- The account and its profile were removed (`accountRemoved: true`, `profileRemoved: true`), and the firewall rules were removed (`rulesRemoved: true`).

Earlier runs on this branch failed before the app launched, and the drive was fixed. [Run 51481752350](https://github.com/streamentry/windows-foundry/actions/runs/51481752350) (commit 8c1fc5d) could not create the account with `net user`: the drive reported exit -1 and "The user name could not be found." The account is now created with the LocalAccounts cmdlets. [Run 51482580398](https://github.com/streamentry/windows-foundry/actions/runs/51482580398) (commit a9abe56) passed every step, before the journal check was added; run 51483155630 is the first run with that check.

Limits, to state with this result: the published exe, unsigned and copied rather than installed. The account did not install the package, and its first launch is a cold start for that account's profile, not a fresh install. One GitHub runner, x64, 96 dpi, with an administrator session that created the account. The block covers this executable's own connections; the drive does not watch sockets. Not covered: the signed or Store-signed package, an installed package run as a standard user, ARM64, a release candidate with its telemetry endpoint allowed, an unreachable update endpoint (the source has no update check) and real OneDrive folders.

Local checks on this PC, 2026-12-24: `foundry validate` passes (19 apps); `tools/tests` 46 OK; `foundry check file-organizer` exits 0 (155 core and 59 Windows tests pass). Both drives parse with 0 errors. Run unelevated in Windows PowerShell 5.1, both modes refuse before any change, write `result: failed` to their summary, and leave no account and no firewall rule.

## Networking blocked, standard user, installed x64 test package (2026-12-25)

Release checklist item 3 (ROADMAP, offline release checks: "a standard user account under the block", on the installed package). `tests/ui/networking-blocked-installed-standard-user.ps1` is the drive that `msix-package.yml` runs through `tools/msix-smoke.ps1 -Drive`, between the first launch and the in-place update. It calls `tests/ui/networking-blocked.ps1 -StandardUser -AppUserModelId`, which runs the flow and checks of the 2026-12-22 installed-package drive, with every launch made by a temporary local account that is not an administrator. Run it from a branch with:

```powershell
gh workflow run msix-package.yml --ref <branch> -f slug=file-organizer -f version=0.1.0 -f flavor=test -f drive=apps/file-organizer/tests/ui/networking-blocked-installed-standard-user.ps1
```

What the installed standard-user variant adds. It uses the same account helpers as the 2026-12-24 outbound run (`tools/uitest/FoundryAccount.psm1`):
- The account `FoStd<8 hex>` is not an administrator and has a random password, kept in memory. The package installed for the administrator is registered for the account from its installed folder, dependencies first (the Windows App Runtime framework, then the app). Nothing is copied.
- A worker process runs as the account and stays logged on for the whole drive. The control request, every activation and the removal of the registration are sent to it as jobs, because the registration and the activation work only while the account's logon session is open.
- The control runs curl.exe as the account, inside the worker: `https://github.com` is reached (exit 0), stopped by a block rule for curl's path (exit 7), and reached again once the rule is removed (exit 0).
- The block rule names the installed executable under `C:\Program Files\WindowsApps\`. Each launch is activated in the worker's session and the process owner is checked to be the account.
- After filing, the move journal must be in the account's own `%LOCALAPPDATA%`. The drive also records whether it is in the package's `LocalCache` (`runAs.journalInPackageLocalCache`).

Result: passed in [run 51668738996](https://github.com/streamentry/windows-foundry/actions/runs/51668738996) (commit 47ebe33, `msix-package.yml`, test-flavor x64 package, Windows Server 2025 runner, 96 dpi). The drive exited 0 (`PASS installed drive networking-blocked-installed-standard-user.ps1: exit=0`). The smoke test also passed the signatures, install, launch, the in-place update from 0.1.0.0 to 0.1.1.0 and uninstall. The optional WACK test "Blocked executables" failed again, as in earlier runs; it is not analysed here. The ARM64 package built in the same run and was not installed. From the drive's `networking-blocked.json` (artifact `msix-test-file-organizer-0.1.0-win-x64`):
- Control as the account: exits 0, 7 and 0. The rule names the installed executable.
- The app process ran as the account (`processUser`). The activation method was `Invoke-CommandInDesktopPackage`: `IApplicationActivationManager` failed with 0x80070520 in the worker, as in the 2026-12-24 run. The app's first launch took 2.2 s (`startupMs` 2172).
- Profile: it did not exist before the worker started and existed after it (`profileBeforeWorkerStart: false`, `profileAfterWorkerStart: true`). The worker's logon creates it, so this is not a cold start of the account's profile.
- Journal: after filing it was in the package's `LocalCache` for the account, under `C:\Users\FoStd...\AppData\Local\Packages\WindowsFoundry.LocalTest.FileOrganizer_kg29vda0cvs3c\LocalCache\Local\WindowsFoundry\file-organizer\move-journal\` (`journalInPackageLocalCache: true`). Both undo steps worked from it.
- Four launches under the block: the first filed 6 invoices and saved both CSV files; the second undid the filing; the third moved the files and undid the move; the fourth found nothing to restore. Every file was back at its original path with its original SHA-256, and the handoff CSV named all 6 suppliers (`suppliersInHandoff: 6`).
- Cleanup: the app was removed for the account (`removedForAccount`). The Windows App Runtime framework stayed registered for the account (`keptForAccount`, "package ... is in use"). The account and its profile were removed (`accountRemoved`, `profileRemoved`: both true), and the firewall rules were removed (`rulesRemoved: true`).

Decision on the kept framework (item 3.1, 2026-12-25): no check is added in this run. The registration is per-user state of an account that is removed with its profile on a runner that is destroyed after the job, and the only check possible after the profile is gone would query a deleted account's SID, which cannot be tested without another CI iteration. The kept framework is therefore recorded, not verified gone. A real check would query the account's registrations before the profile is removed, after the framework can be removed. That stays open.

Limits, to state with this result: the test-flavor package, signed with a temporary local certificate, not the signed or Store package; one GitHub runner, x64, 96 dpi; the block covers this executable only, and the drive does not watch sockets (outbound-traffic runs cover that); the profile was created by the worker's logon, not a cold start; the Windows App Runtime framework was kept, not verified gone. Not covered: the signed or Store-signed package, ARM64 (built, not run), an unreachable update endpoint (the source has no update check) and real OneDrive folders.

Local checks on this PC, 2026-12-25: `foundry validate` passes (20 apps); `tools/tests` 48 OK; `foundry affected --base origin/main` lists `file-organizer`; `foundry check file-organizer` exits 0 (build 0 warnings and 0 errors; 155 core and 59 Windows tests pass). The drive parses with 0 errors under Windows PowerShell 5.1. Run without an elevated session (`networking-blocked.ps1` with the same arguments, in Windows PowerShell 5.1), it stops before any change: exit 1, `result: failed` in its summary, no firewall rule and no `FoStd` account left on this PC.

## Disk full on a 64 MB NTFS volume (2026-12-23)
Release checklist item 2.3, the disk-full half. New drive `tests/ui/disk-full.ps1` attaches a 64 MB fixed virtual disk on a free drive letter, formats it NTFS and fills it with zeros in shrinking chunks until a write is refused. It is a positive control: a 64 KB write must be refused, or the run fails. The invoice task then runs through the app's window on that volume, in three launches:
1. Full volume: read and confirm 12 synthetic text invoices, File invoices, Save handoff, then Undo batches.
2. Space freed (the filler is deleted): Undo batches until nothing is filed; read, confirm and file all 12; Save handoff; close.
3. Undo batches until every invoice is back at its original path.

After every step each invoice must be at exactly one of its two paths (its original name, or `Filed\2026-11\<date> <supplier> <id>.txt`) with its original SHA-256. The inbox may hold no other file except the CSV exports, so a partial CSV or a temporary report fails the run.

Results (GitHub's Windows runner, Windows Server 2025, administrator account, 96 dpi, en-US):

| Run | Build | Result |
| --- | --- | --- |
| [51121911148](https://github.com/streamentry/windows-foundry/actions/runs/51121911148) (`ui-capture.yml`) | cef3d4e, published x64 Native AOT exe | drive exit 0 in 15.7 s |
| [51124412013](https://github.com/streamentry/windows-foundry/actions/runs/51124412013) (`ui-capture.yml`) | 1e74ed1, same exe; logs the filing status | drive exit 0 in 16.6 s |
| [51124427040](https://github.com/streamentry/windows-foundry/actions/runs/51124427040) (`msix-package.yml`) | 1e74ed1, x64 test MSIX installed | drive exit 0 against the installed `FileOrganizer.App.exe`; signature, in-place update 0.1.0.0 to 0.1.1.0 and uninstall pass |

What the runs show (the counts are identical in all three; the installed-package summary is quoted):
- Volume: a fixed NTFS volume of 65,990,656 bytes. Free space reaches 0 bytes and a 64 KB write is refused with `0x80070070` (ERROR_DISK_FULL).
- Full volume, File invoices: "Filed 4 invoices; 8 held back." Every invoice was at exactly one of its two paths with its SHA-256, and the 8 held back stayed in place.
- Save handoff on the full volume: refused with "There is not enough space on the disk." No handoff CSV and no `.invoice-report-*.tmp` was left in the inbox.
- Undo batches on the full volume: all 12 back at their original paths (the 4 moved ones restored while the volume was still full).
- Space freed (53,624,832 bytes free): File invoices filed 12 of 12; Save handoff wrote one CSV that names all 12 suppliers; Undo batches restored all 12 and the drive's final check passed.
- The installed package's journal was found under its `LocalCache` (`...\Packages\WindowsFoundry.LocalTest.FileOrganizer_kg29vda0cvs3c\LocalCache\...\move-journal`), as in the earlier installed-package runs.

Findings, for owner review (none is fixed in this change):
1. A filing batch on a full volume moves part of the batch: 4 of 12 here, with 8 held back and a per-file reason. Nothing was lost or overwritten, but that month's handoff stays partial until space is freed. The drive checks the files, not the reason text shown on each row.
2. The export error shows the .NET runtime's message with the temporary report's name (`.invoice-report-<guid>.tmp`), not the file the user chose. It is English in every locale. A localized message that names the chosen file would fix it, but it needs new strings in all 31 locales.
3. The filing status reads "Filed 4 invoices; 8 held back. Undo batches undoes this. Export handoff CSV lists every file." The middle sentence is awkward English. It is an existing string, so the copy needs review in every locale.

Not covered: the category Move (Scan, then Move) on a full volume, which uses the same journal but creates category folders; a standard user account; a real OneDrive placeholder (the other half of item 2.3); ARM64 (the drive ran on x64 only; the ARM64 job built its package); PDF and scanned invoices; and any disk that is not a virtual disk. The drive needs an elevated session, so it did not run on this PC's desktop. Non-elevated check on this PC: the drive refuses before it creates a disk, writes its summary with `result: failed`, and exits 1.

Local checks (2026-12-23): `foundry validate` passes (19 apps); `tools/tests` 42 OK; `foundry affected --base origin/main` lists all 19 apps, because the work log sits outside the app-scoped paths; `foundry check file-organizer` on this PC: build succeeded with 0 warnings and 0 errors; 155 core and 59 Windows tests pass (the Windows tests took about 13 minutes here).

Store: not submitted. Partner Center enrollment is pending per [docs/STORE_ACCOUNT_SETUP.md](../../docs/STORE_ACCOUNT_SETUP.md) (last checked 2026-12-18; not verified live by this run).

## Category Move on a full 64 MB NTFS volume (2026-12-23)
Release checklist item 2.3, the category half. New drive `tests/ui/category-move-full.ps1` runs the category Move (Scan, then Move) on the same kind of volume as `disk-full.ps1`. The virtual-disk helpers that both drives use now live in `tests/ui/FullVolume.psm1`; `disk-full.ps1` imports them and its checks are unchanged.

The drive makes a 64 MB fixed NTFS volume, writes 12 synthetic files (four each for Images, Documents and Archives, by extension) into an inbox on it, and fills the volume until it refuses a 64 KB write. Then it drives the app's window in two launches:
1. Full volume. Scan lists 12 eligible files with no conflicts. Move: each file must be at exactly one of its two paths (the inbox root, or its category folder) with its original SHA-256; the batch must have one journal entry per file; the results list must show one row per file (a moved file names its category, a held file gives a reason); the status line counts must equal the disk. If anything moved, Undo batches must offer the same number and restore it.
2. Space freed (the filler is deleted). Undo until nothing is in a category folder; Scan and Move, where all 12 must move; undo until every file is back at the inbox root with its SHA-256; no journal batch left unfinished.

The file names are about 125 characters, a realistic long name. The first version of the drive used short names (`photo-01.jpg`), which is the first row below.

Results (GitHub's Windows runner, Windows Server 2025, administrator account, 96 dpi, en-US):

| Run | Build | Result |
| --- | --- | --- |
| [51173178271](https://github.com/streamentry/windows-foundry/actions/runs/51173178271) (`ui-capture.yml`) | 56d53f8, short names, published x64 exe | drive exit 0 in 13.2 s; full volume: 12 of 12 moved; undo on the full volume restored 12; space freed: 12 of 12 moved, and undo restored all 12 |
| [51174553931](https://github.com/streamentry/windows-foundry/actions/runs/51174553931) (`ui-capture.yml`) | 6bd8df3, long names, published x64 exe | drive exit 0 in 13.1 s; full volume: 0 moved, 12 held, each row "Skipped: There is not enough space on the disk."; space freed: 12 of 12 moved, and undo restored all 12 |
| [51174578305](https://github.com/streamentry/windows-foundry/actions/runs/51174578305) (`msix-package.yml`) | 6bd8df3, long names, x64 test MSIX installed by `msix-smoke.ps1`, both drives run in its install | disk-full.ps1 (now on FullVolume.psm1) and category-move-full.ps1 both exit 0; signature, in-place update 0.1.0.0 to 0.1.1.0 and uninstall pass |

What the runs show:
- Volume: a fixed NTFS volume of 65,990,656 bytes. Free space reaches 0 bytes and a 64 KB write is refused with `0x80070070`.
- Short names: the category folders were created, and all 12 files moved on the full volume. Undo on the full volume restored all 12.
- Long names: none of the 12 files moved. Creating each category folder failed with "There is not enough space on the disk.", and the message names the folder. Each file stayed in place, and its row gives that reason. No file was lost, overwritten or changed.
- Space freed (53,575,680 bytes free): all 12 files moved, and undo restored all 12. The journal batches were finished.
- Installed package (run 51174578305): the same results as the published exe, and no category folder was left behind on the full volume. After the final undo the inbox keeps the three empty category folders the Move created (Archives, Documents, Images). The journal was found under the package's `LocalCache`, as in the earlier installed-package runs.

Findings, for owner review (none is fixed in this change):
1. On a full volume the category Move depends on whether the category folder can be created. In the long-name run it could not, so every file was held, and nothing was filed until space returned. Mixed outcomes (some files moved, some held) were not observed.
2. The row reason is the .NET message, which names the folder path (`'V:\...\inbox\Images'`). It is English in every locale, like the export error in the disk-full section.
3. The long-name version did not exercise undo on the full volume, because nothing moved. The short-name version did (run 51173178271).
4. Undo leaves the category folders in place. After the final undo the inbox keeps its three empty category folders (Archives, Documents, Images), which the Move created. Undo restores files only; whether it should also remove folders it created is an owner decision.

Not covered: a standard user; a real OneDrive placeholder (the other half of item 2.3); ARM64; a full volume with mixed outcomes; any disk that is not a virtual disk.

Local checks (2026-12-23): `foundry validate` passes (19 apps); `tools/tests` 42 OK; `foundry check file-organizer` on this PC: build succeeded with 0 warnings and 0 errors, 155 core and 59 Windows tests pass; the drives' PowerShell parses with 0 errors; both drives run without elevation, refuse before they create a disk, write their summary with `result: failed` and exit 1. `foundry affected --base origin/main` lists all 19 apps because the work log sits outside the app-scoped paths, as before.

Store: not submitted. Partner Center enrollment is pending per [docs/STORE_ACCOUNT_SETUP.md](../../docs/STORE_ACCOUNT_SETUP.md) (last checked 2026-12-18; not verified live by this run).

## Outbound traffic on the installed x64 test package (2026-12-23)
Release checklist item 3.2 on the installed package. `tests/ui/outbound-traffic.ps1` now takes `-AppUserModelId`, like the installed-package drives before it: it finds the move journal under the package's LocalCache as well as `%LOCALAPPDATA%`, keeps its sandbox under `%USERPROFILE%` (writes under `%TEMP%` by an MSIX-installed app are redirected into its package), starts the app by its package activation, and maximizes the window before it drives it. It runs through `tools/msix-smoke.ps1 -Drive`, between the first launch and the in-place update, on GitHub's Windows Server 2025 runner. Run it from a branch with:

```powershell
gh workflow run msix-package.yml --ref <branch> -f slug=file-organizer -f version=0.1.0 -f flavor=test -f drive=apps/file-organizer/tests/ui/outbound-traffic.ps1
```

The flow is the one from 2026-12-20 on the published exe: launch; read, confirm and file 6 synthetic text invoices; save both CSV files; close; relaunch and undo the filing; relaunch, Scan, Move and undo; relaunch with nothing left to restore, then 10 s idle. Every file must end at its original path with its original SHA-256.

Results. The test flavor has no telemetry endpoint, so no socket is expected:

| Run | Build | Result |
| --- | --- | --- |
| [51217613175](https://github.com/streamentry/windows-foundry/actions/runs/51217613175) (`msix-package.yml`, x64 test MSIX installed by `msix-smoke.ps1`) | 154ae6e | Drive exit 0. Startup 1480 ms. The positive control saw both ends of its loopback connection (`seen=2`). **App sockets 0, unexpected 0**, mean poll 13.3 ms. Smoke test: both signatures valid; install; launch, responding after 2 s; this drive; in-place update 0.1.0.0 to 0.1.1.0; relaunch, responding; uninstall. WACK on the test package: PASS (informational for the test flavor). |
| [51217607730](https://github.com/streamentry/windows-foundry/actions/runs/51217607730) (`ui-capture.yml`, published x64 exe, built without telemetry values) | 154ae6e | Drive exit 0 in 17.9 s. **App sockets 0, unexpected 0**, mean poll 13.6 ms. |
| [51216895052](https://github.com/streamentry/windows-foundry/actions/runs/51216895052) (`ui-capture.yml`) | 3fd2745 | Failed after filing with "Element not found: Recovery". The runner's 754 px window moves Recovery, Scan and Move into the overflow menu. Fixed by maximizing the window before driving it, as the other drives already do (154ae6e). The MSIX run dispatched with the same drive on 3fd2745 (51216900100) was cancelled. |

What this shows: on one Windows Server 2025 x64 runner, the installed test package and the published exe opened no socket during launch, invoice filing, CSV export, undo, move, restart or idle. The release build is configured with telemetry and is expected to connect only to its telemetry endpoint; this run does not test that build.

Checks run on this PC (2026-12-23): `foundry validate` passes (19 apps); `tools/tests` 42 OK; `foundry check file-organizer`: build succeeded with 0 warnings and 0 errors, 155 core and 59 Windows tests pass; `foundry affected --base origin/main` lists all 19 apps (the work log's `ideas/` path rule). The drive's PowerShell parses with 0 errors. Its failure path ran on this PC against `where.exe`, which has no window: the positive control saw both ends of its loopback connection, the drive stopped with "App exited during startup", wrote its summary with `result: failed`, kept no journal and exited 1. The happy path needs an app window and ran on GitHub's runner only.

Not covered, so checklist item 3.2 stays open: the release candidate with its telemetry endpoint allowed (run the drive with `-AllowRemote` set to that endpoint's addresses); a standard user (the runner is an administrator); ARM64 installed (the ARM64 job only builds); PDF and scanned invoices (this drive reads text fixtures); sockets that open and close between polls, or before the watcher learns the app's process id when its window appears; DNS lookups, which the Windows DNS Client service makes.

Store: not submitted. Partner Center enrollment is pending per [docs/STORE_ACCOUNT_SETUP.md](../../docs/STORE_ACCOUNT_SETUP.md) (last checked 2026-12-18; not verified live by this run). This test-flavor evidence is not Store evidence.

## Outbound traffic with PDF and scanned invoices (2026-12-23)
Release checklist item 3.2, the PDF and scanned-invoice part. `tests/ui/outbound-traffic.ps1` now adds two synthetic PDFs (`ocr-pdf-01.pdf`, `ocr-pdf-02.pdf`) and two synthetic scans (`ocr-scan-01.png`, `ocr-scan-02.png`) to the inbox; `-Pdfs 2 -Scans 2` by default. The new `tests/ui/InvoiceFixtures.psm1` writes them. The PDF uses the layout of the test project's `MiniPdf` (standard Helvetica, 11 pt, text at x = 50, lines 18 pt apart). Each scan is a 150 dpi US Letter page (1275 × 1650 px) of black text on white. Every document carries the five labeled fields with its own invoice number, and the text is invented.

Flow change, step 1: the app reads the six text invoices and the four PDFs and scans through Windows OCR. The drive confirms the six text invoices as before. The first PDF is then the form's next unconfirmed row, so the drive waits until OCR has pre-filled its total (expected 219.00) and logs the value. It fails after 15 s if OCR pre-fills no total. The PDFs and scans are not confirmed or filed. Step 3's Scan and Move include them, undo restores them, and the SHA-256 check covers every file as before.

Results (both runs on commit ce75eee):

| Run | Build | Result |
| --- | --- | --- |
| [51255056257](https://github.com/streamentry/windows-foundry/actions/runs/51255056257) (`ui-capture.yml`, published x64 exe built without telemetry values) | ce75eee | Drive exit 0 in 22.9 s. OCR pre-filled the first PDF's total as 219.00 (expected 219.00). Status: "6 confirmed, 4 left to confirm". **App sockets 0, unexpected 0.** Positive control `seen=2`; mean poll 13.2 ms. |
| [51255061333](https://github.com/streamentry/windows-foundry/actions/runs/51255061333) (`msix-package.yml`, x64 test MSIX installed by `msix-smoke.ps1`) | ce75eee | Drive exit 0 with the same OCR total and status. **App sockets 0, unexpected 0.** Mean poll 13.5 ms. Smoke test: both signatures valid; install; launch 0.1.0.0 responsive after 2 s; this drive; in-place update 0.1.0.0 to 0.1.1.0; launch 0.1.1.0 responsive; uninstall. WACK overall PASS; its optional tests "General metadata correctness" and "Blocked executables" failed, as on 2026-12-22, not analysed. ARM64 built only. |

Checks run on this PC (2026-12-23): `foundry validate` passes (19 apps); `foundry check file-organizer` passes, 155 core and 59 Windows tests, 0 failed; `foundry affected --base origin/main` lists all 19 apps once the work log is in the diff (its `ideas/` path rule, as on earlier PRs; with only the drive commit it listed `file-organizer` alone); both PowerShell files parse with 0 errors. The generated fixtures were checked: the PDF's cross-reference offsets point at objects 1 to 5 and the file ends with `%%EOF`; the PNG is 1275 × 1650 px at 150 dpi. A single-pass Windows OCR read on this PC, not the app's two-pass pipeline, gave `Total: 219.00` for the PDF and `Total: 236.00` for the scan. It read the label "Invoice ID" as "Invoice D" and "Invoice II)". The app's label rules decide what it pre-fills; the drive checks neither the ID nor the supplier.

What this shows: on one Windows Server 2025 x64 runner, the published exe and the installed test package opened no socket while they read PDF and scanned invoices through Windows OCR, confirmed six text invoices, filed them, saved both CSV files, undid the filing, moved and restored every file, restarted and idled. OCR is local (Windows.Data.Pdf and Windows.Media.Ocr; see the OCR sections above).

Not covered, so item 3.2 stays open: the release candidate with its telemetry endpoint allowed (run the drive with `-AllowRemote`); a standard user; ARM64 installed; real supplier invoices and phone photographs (skew and rotation have their own tests, see "Invoice Inbox: rotated scans"); OCR languages other than en-US; sockets that open and close between polls, or before the watcher learns the app's process id; DNS lookups, which the Windows DNS Client service makes.

Store: not submitted. Partner Center enrollment is pending per [docs/STORE_ACCOUNT_SETUP.md](../../docs/STORE_ACCOUNT_SETUP.md) (last checked 2026-12-18; not verified live by this run). This test-flavor evidence is not Store evidence.

## Outbound traffic as a standard user, published x64 exe (2026-12-24)

Release checklist item 3.2 with the standard-user condition of the offline release checks ([ROADMAP](../../docs/ROADMAP.md#offline-release-checks): "a standard user account"). `tests/ui/outbound-traffic-standard-user.ps1` is the drive that `ui-capture.yml` calls. It calls `tests/ui/outbound-traffic.ps1 -StandardUser`, which runs the flow and the socket watcher of the 2026-12-20 published-exe drive, with every launch made by a temporary local account that is not an administrator. Run it from a branch with:

```powershell
gh workflow run ui-capture.yml --ref <branch> -f slug=file-organizer -f drive=apps/file-organizer/tests/ui/outbound-traffic-standard-user.ps1
```

What the standard-user variant adds:
- The account, the copy of the exe and the sandbox come from `tools/uitest/FoundryAccount.psm1`, the module that `networking-blocked.ps1` now uses too (before this change, the helpers were inline in `networking-blocked.ps1` only).
- Each launch starts with `Start-Process -Credential`, the account's own TEMP, TMP, LOCALAPPDATA, APPDATA and USERPROFILE, and a check through WMI that the app process belongs to the account. The account's profile does not exist before its first launch, which is a cold start.
- The watcher registers the process id of each launch's app process, as the other runs do. The elevated drive reads the IP Helper tables, so the account needs no socket rights.
- Undo in steps 2 and 3 can succeed only if the move journal is in the account's own `%LOCALAPPDATA%`. The account, its profile and the copy are removed afterwards; the copy and the sandbox are kept when the run fails.

Result: passed in [run 51516803819](https://github.com/streamentry/windows-foundry/actions/runs/51516803819) (commit 0196139, `ui-capture.yml`, published x64 exe, Windows Server 2025 runner, 96 dpi). The drive exited 0 in 48 s. From its `outbound-traffic.json` and log:
- The app process ran as the account (`processUser`). The first launch took 21.1 s, as a cold start creates the profile.
- OCR pre-filled the first PDF's total as 219.00, the expected value, under the standard account. Six text invoices were confirmed and filed, both CSV files were saved, and the filing, the move and the Undo batches all worked.
- **App sockets 0, unexpected 0**, over 3,281 polls (mean poll 13.2 ms). The positive control saw both ends of its loopback connection.
- The account and its profile were removed (`accountRemoved: true`, `profileRemoved: true`).

The same change re-runs the default path that the restructuring touched:
- Published x64 exe, without the standard account ([run 51517999534](https://github.com/streamentry/windows-foundry/actions/runs/51517999534), commit 0196139): drive exit 0 in 21.2 s; **app sockets 0, unexpected 0**; mean poll 10.3 ms; OCR total 219.00.
- Installed x64 test package, through `msix-smoke.ps1 -Drive` ([run 51518028625](https://github.com/streamentry/windows-foundry/actions/runs/51518028625), `msix-package.yml`, commit 0196139): the drive passed with **app sockets 0, unexpected 0** and mean poll 13.4 ms. The smoke test passed its signatures, install, launch and responsiveness, in-place update from 0.1.0.0 to 0.1.1.0, and uninstall. The Windows App Certification Kit overall passed; its optional test "Blocked executables" failed again, as on 2026-12-23, and was not analysed.

Shared-account regression check: `networking-blocked-standard-user.ps1` ran on the new module ([run 51517416656](https://github.com/streamentry/windows-foundry/actions/runs/51517416656), commit 0196139) and passed. The control exited 0, 7 and 0; the app ran as the account; the profile did not exist before the first launch; the journal was in the account's `%LOCALAPPDATA%` after filing; all six suppliers were in the handoff CSV; the account, its profile and the firewall rules were removed.

Limits, to state with this result: the published exe is copied to `C:\ProgramData` and is unsigned, and the account is created for each run on one GitHub runner (x64, 96 dpi, an administrator session). The first launch of the account is a cold start, not a fresh install. The watcher attributes sockets only to the app's own process id, so connections of child processes (for example a WebView2 host) and DNS lookups are not counted, and the drive does not record the process tree. A connection that opens and closes between two polls can be missed.

Not covered, so item 3.2 stays open: the signed or Store-signed package, an installed package run as a standard user, ARM64, a release candidate with its telemetry endpoint allowed, and real OneDrive folders.

Local checks on this PC, 2026-12-24: `foundry validate` passes (20 apps); `tools/tests` 46 OK; `foundry affected --base origin/main` lists all 20 apps, because the change touches the shared UI module in `tools/uitest`; the three drive scripts and the module parse with 0 errors under Windows PowerShell 5.1. Run unelevated, both standard-user drives refuse before any change, write `result: failed` to their summary and exit 1, and leave no account behind. `foundry check file-organizer` exits 0 on this PC: the build has 0 warnings and 0 errors, and 155 core and 59 Windows tests pass. The Windows run took 10 min 53 s. It is long because the OCR ground-truth tests in `OcrGroundTruthTests.cs` take about 35 s per case; they have been in the suite since 2026-12-15.

## Outbound traffic as a standard user, installed x64 test package (2026-12-24)

Release checklist item 3.2 on the installed package, with the standard-user condition. `tests/ui/outbound-traffic-installed-standard-user.ps1` is the drive that `tools/msix-smoke.ps1 -Drive` runs after the first install, through the `drive` input of `msix-package.yml`. It calls `tests/ui/outbound-traffic.ps1 -StandardUser -AppUserModelId`, so the flow and the socket watcher are those of the published-exe drive. Run it from a branch with:

```powershell
gh workflow run msix-package.yml --ref <branch> -f slug=file-organizer -f drive=apps/file-organizer/tests/ui/outbound-traffic-installed-standard-user.ps1
```

How a standard account gets the installed app (this is where the iterations below went):
- The package the administrator installed is registered for the account from its installed folder, dependencies first (`Add-AppxPackage -DisableDevelopmentMode -Register`, `Register-FoundryPackageForAccount`). Nothing is copied.
- One worker process runs as the account for the whole drive (`Start-FoundryAccountSession`). Registration, activation and removal run as jobs in it. A short `-Credential` process ends its logon session, and removing the package then failed with "a user was logged off" (0x80073D19).
- The worker starts with the account's own TEMP, TMP, LOCALAPPDATA, APPDATA and USERPROFILE, as the published launch does. Without them the worker's `Add-Type` could not write to the runner's temp folder.
- The app is started with `Invoke-CommandInDesktopPackage`, which runs it with its package identity. The shell's `IApplicationActivationManager::ActivateApplication` was refused for the worker with 0x80070520 ("A specified logon session does not exist"), and `shell:AppsFolder` with "Access is denied". The drive records every attempt in `runAs.activation`.

Result: passed in [run 51646838766](https://github.com/streamentry/windows-foundry/actions/runs/51646838766) (commit 4e45950, `msix-package.yml`, test flavor, x64 package on Windows Server 2025, 96 dpi). The smoke test passed its signatures, install, launch and responsiveness, the drive (exit 0), the in-place update from 0.1.0.0 to 0.1.1.0, and uninstall. The ARM64 package was built, not run. From `outbound-traffic.json` and the drive's log:
- The app process ran as the account (`processUser`), started by `Invoke-CommandInDesktopPackage` after `IApplicationActivationManager` was refused.
- The positive control saw both ends of its loopback connection (3 sockets). OCR pre-filled the first PDF's total as 219.00, the expected value. Six text invoices were confirmed and filed, both CSV files were saved, and filing, the move and both Undo batches all worked.
- **App sockets 0, unexpected 0**, over 3,580 polls (mean poll 12.8 ms).
- Cleanup: the app's registration for the account was removed. The Windows App Runtime framework that the account also registered could not be removed ("in use"), so the drive records it under `keptForAccount`. The account and its profile were removed (`accountRemoved`, `profileRemoved`), and `cleanupFailure` is null. Whether the kept framework registration is gone with the profile is not verified.

The account's profile is created by its first logon, which is the worker's start, before the app's first launch (`profileAfterRegistration: true`). So this run is not a cold start of the profile. The app's first launch took 2.0 s.

The same change re-ran the standard-user drives on the published exe and on the shared helpers:
- Published x64 exe as a standard account ([run 51649307190](https://github.com/streamentry/windows-foundry/actions/runs/51649307190), head 4e45950): drive exit 0 in 39.3 s; `processUser` is the account; **app sockets 0, unexpected 0**; the positive control saw 3 sockets.
- Networking blocked, standard user, published x64 exe ([run 51648717937](https://github.com/streamentry/windows-foundry/actions/runs/51648717937), head 4e45950): drive exit 0 in 49.8 s; the control exited 0, 7 and 0 (`asStandardUser=True`); 6 invoices and 6 suppliers in the handoff CSV.

Failed attempts on the way, kept as evidence of the cause (none of them is a result for the app):
- [51633337454](https://github.com/streamentry/windows-foundry/actions/runs/51633337454) and [51635359928](https://github.com/streamentry/windows-foundry/actions/runs/51635359928): the account's registration launcher failed with "The parameter is incorrect". The first run had `-WindowStyle Hidden`; the second did not, and failed the same way, because its command was long (about 3,000 characters encoded).
- [51637359382](https://github.com/streamentry/windows-foundry/actions/runs/51637359382) (a temporary probe through `ui-capture.yml`, deleted before merge): a short command started in every form; an 8,319-character command failed with the same error; a script file started. The window style was not the cause.
- [51638037185](https://github.com/streamentry/windows-foundry/actions/runs/51638037185): the launcher that ran activation exited with code 1, and removing the package failed with "a user was logged off". Both led to the worker design.
- [51640340696](https://github.com/streamentry/windows-foundry/actions/runs/51640340696): `New-LocalUser` refused the generated password (InvalidPasswordException). A plain random draw has no digit about 2% of the time, and Windows needs three of four kinds of character. The generator now includes each kind.
- [51641904447](https://github.com/streamentry/windows-foundry/actions/runs/51641904447): `shell:AppsFolder` from the worker: "Access is denied".
- [51643789821](https://github.com/streamentry/windows-foundry/actions/runs/51643789821): `Add-Type` in the worker could not write to the runner's temp folder.
- [51645591849](https://github.com/streamentry/windows-foundry/actions/runs/51645591849): `IApplicationActivationManager::ActivateApplication`: 0x80070520, no logon session the activation service knows. The run that passed started the app with `Invoke-CommandInDesktopPackage` instead.

Limits, to state with this result:
- The package is the test flavor, signed with a temporary local certificate that is trusted only during the run. It is not the signed or Store package.
- The account exists for one run on one runner, and its worker has no interactive logon session, which the activation service requires for the shell's route. A real standard user has an interactive session, so the activation path on a PC may differ. The package identity and the socket result are what this run shows.
- The move journal's location is not recorded by this run, so the result does not show that the journal was in the package's `LocalCache`.
- The watcher attributes sockets only to the app's own process id, as in the published-exe section. Connections of child processes and DNS lookups are not counted, and a connection between two polls can be missed.

Not covered, so item 3.2 stays open: the signed or Store-signed package, ARM64 (built, not run), and real OneDrive folders.

Local checks on this PC, 2026-12-25: `foundry validate` passes (20 apps); `tools/tests` 48 OK; `foundry check file-organizer` exits 0 (build 0 warnings, 0 errors; 155 core and 59 Windows tests pass; the Windows run took about 10 min); `foundry affected --base origin/main` lists all 20 apps, because the change touches the shared UI module in `tools/uitest`. The drive, the module and the job scripts they write parse with 0 errors under Windows PowerShell 5.1, and the activation's C# compiles. The password generator was checked for 300 draws with `Get-Random` as a stand-in, because the generator's `RandomNumberGenerator.GetInt32` exists only in PowerShell 7, where the drive runs; the CI runs above used the real generator. No account was created on this PC.

## Release candidate, outbound traffic with a test endpoint (2026-12-24)

Release checklist item 3, the release candidate with its telemetry endpoint allowed. The owner decided on 2026-12-24 that a test-endpoint control counts as the "never uploaded" gate, and that the real telemetry endpoint and key stay out of test runs (AGENTS.md). `tests/ui/outbound-release-candidate.ps1` is the drive, and `tests/ui/TelemetryCapture.psm1` holds its helpers. Run it from a branch with:

```powershell
gh workflow run ui-capture.yml --ref <branch> -f slug=file-organizer -f drive=apps/file-organizer/tests/ui/outbound-release-candidate.ps1
```

What it does, in order:
1. It creates a 32-byte key for the run and a self-signed certificate for 127.0.0.1, and opens a TLS listener on a free loopback port. The certificate is added to the machine's trusted roots with `certutil` and removed at the end. The drive refuses to run outside GitHub Actions and without an elevated session.
2. It publishes the x64 Native AOT exe (version 0.0.2) with the telemetry values set as `FoundryTelemetry*` environment variables, never as command-line properties: the loopback endpoint, the generated key, the key id `rc-test`, environment `production` and distribution `direct`. The owner's endpoint and key are not read.
3. It runs `outbound-traffic.ps1` against that exe with 127.0.0.1 allowed: the same invoice flow as the published-exe drive (read, confirm, file, export, undo, move, undo, idle, in four launches). The watcher records every socket the app owns.
4. It checks that every socket the app owns goes to the test port, that every request is `POST /v1/ingest`, and that every envelope opens with the run's key (AES-256-GCM in the factory format of `libs/Foundry.Telemetry`, additional data `telemetry:v1:rc-test:POST:/v1/ingest`). Every batch must match the allowlist: the app and environment, identifier-only metadata, the five lifecycle events only, their numeric properties only, UUID ids, and no fixture text, file name, user name or computer name. At least one batch must carry `session_start` or `first_open`.

The decryptor and the batch rules are self-tested first: against `libs/Foundry.Telemetry.Tests/vector.json` (the library's own known answer), a tampered envelope, a wrong key, and 17 invalid batches (an unknown event, a file name in a property, a text number, a path, another app id, fixture text as a value, and others). The self-test passed 23 checks in Windows PowerShell 5.1 on this PC and in PowerShell 7 on the runner.

Results, GitHub's Windows Server 2025 runner, `ui-capture.yml`, 96 dpi. The default 0.0.1 build is captured as before; the telemetry build is 0.0.2.
- [Run 51599019936](https://github.com/streamentry/windows-foundry/actions/runs/51599019936), commit 3bc6ba6: passed. The drive exited 0 in 61.5 s. 5 requests, 5 batches, 10 events. App sockets 4, all to the test endpoint, 0 unexpected, mean poll 13.4 ms. The certificate was added and removed.
- [Run 51599709518](https://github.com/streamentry/windows-foundry/actions/runs/51599709518), commit 676d6e5: passed with the same checks. The drive exited 0 in 72 s. 3 requests, 3 batches, 10 events: `first_open` 1, `session_start` 5, `session_end` 4, one install id. App sockets 4, all to the test endpoint, 0 unexpected, mean poll 13.2 ms.

The number of requests differs between the two runs because the app batches events by the timing of each flush; the event totals agree. The second run prints the event names and counts (names only, no values) in the uploaded drive log.

Earlier attempt, not counted: [run 51593703279](https://github.com/streamentry/windows-foundry/actions/runs/51593703279) stopped after the self-test passed and before the build started, and was cancelled after about 28 minutes. Its job log has no error text, and the cause is not confirmed. That version created the certificate with `New-SelfSignedCertificate` in PowerShell 7 and added it to the current user's roots with `X509Store.Add`; a security prompt on the runner's desktop is one possible cause, not a confirmed one. The version above creates the certificate in a Windows PowerShell 5.1 child process, trusts it with `certutil`, time-limits each child process, and prints a line for each stage.

Limits, to state with this result:
- The endpoint is a loopback test endpoint on the runner, not the owner's service. The check shows what the app sends to that endpoint, in the shape the service accepts. It does not exercise the production endpoint, its DNS name or its certificate.
- The ingest key is embedded in every shipped exe and can be extracted (telemetry.md), so the evidence is the payload the app sends, not the secrecy of the key.
- The build is the published x64 Native AOT exe, not the Store-signed MSIX package, so the `microsoft_store` distribution value is not exercised.
- Sockets are attributed to the app's own process only, a connection between two polls can be missed, and DNS lookups are not attributed.
- The allowlist used by the check mirrors `TelemetryPolicy` and the batch shape in `TelemetryClient` as of 2026-12-24. A library change must update the check.
- The machine trust for the test certificate exists only during the run. The drive reports whether it removed it.

Not covered, so item 3 stays open: a standard user on the installed package, and ARM64. The Store text in `store/listing.json` does not say "never uploaded"; the owner decides whether it may.

Local checks on this PC, 2026-12-24: `foundry validate` passes (20 apps); `foundry affected --base origin/main` lists `file-organizer`; the self-test passes 23 checks in Windows PowerShell 5.1; both new files parse with 0 errors and are ASCII only. `foundry check` was not run on this PC because no app code changed; the file-organizer build shard of Foundry CI runs on the PR.

## Running batch state (2026-12-23)

Release checklist item 4 asks for every state the Move flow shows, captured from the real build. This run adds the last one, the running state, with the same drive, [tests/ui/batch-states.ps1](../../apps/file-organizer/tests/ui/batch-states.ps1). The four earlier states are unchanged.

How it is captured. The app reads every file twice before it renames it: `MoveJournal.Prepare` hashes the source (SHA-256), and `Matches` hashes it again before `File.Move`. A synthetic 8 GiB sparse text file (no disk space; it reads as zeros) therefore keeps the batch busy for several seconds, with no test hook in the app. The drive clicks Move through UI Automation and waits for the status line to read "Recording recovery information and moving files...". It captures the window, checks that Move is disabled, and reads the status again after the capture. If the line is still there, the batch was running when the image was taken. The batch then finishes, and the file's placement and SHA-256 are checked as in the other states.

Results, GitHub's Windows runner, published x64 exe, `ui-capture.yml` with the drive `batch-states.ps1`:

| Run | Commit | Result |
| --- | --- | --- |
| [51296509688](https://github.com/streamentry/windows-foundry/actions/runs/51296509688) | 518ae3e | Failed in the running case only; the other four states passed. The fault was in the drive: the local variable `$running` overwrote the `[switch]$Running` parameter (PowerShell names are case-insensitive), so the capture could not be read back. Renamed to `$runCapture`; no app code changed. |
| [51297422620](https://github.com/streamentry/windows-foundry/actions/runs/51297422620) | 89cb4c0 | Exit 0 in 35.9 s; all five states PASS. Running: the status during the capture read "Recording recovery information and moving files...", Move was disabled, and the status after the capture read the same line. The batch then ended "1 moved; 0 skipped", with `invoice-large.txt` in `Documents` at its original SHA-256. |

What `running.png` shows (run 51297422620): the status line at the bottom reads "Recording recovery information and moving files...". Folder, Invoice review, File confirmed, Export handoff CSV, Export CSV, Preview, Move and Undo batches are disabled. The results list still holds the preview row, `invoice-large.txt → Documents\invoice-large.txt`.

Findings for owner review (not fixed; each needs a decision, and new text needs localized strings in all 31 locales):
1. No progress indicator. `MainWindow.xaml` has no progress ring or bar, so during a long batch the status line is the only sign of work, and it does not say how far the batch has got.
2. The results list keeps the preview rows, with arrows, while the batch runs. They read like moves still to come. The error state has the same problem (2026-12-22, finding 2).
3. No Cancel during a batch. Busy disables every command, so a long batch runs to its end. Whether a batch should be cancellable is an owner design decision. The journal recovers an interrupted batch after a kill (the kill sections above).

Verification: `foundry validate` passes (19 apps). `foundry check file-organizer` on this PC: 155 core and 59 Windows tests pass, exit 0 (the app code is unchanged). The drive parses with 0 errors in Windows PowerShell 5.1; CI runs it under pwsh 7.

Not covered: the running state on the installed MSIX package and on ARM64 (the drive takes no `-AppUserModelId`); a batch of many files (one file sets this batch's length); Narrator's announcement of the status change; 150% and 200% scale.

Evidence: `evidence.json` gains `batch-running-state` (not public).

Store: not submitted. Partner Center enrollment is pending per [docs/STORE_ACCOUNT_SETUP.md](../../docs/STORE_ACCOUNT_SETUP.md) (last checked 2026-12-18; not verified live by this run).

## Store listing draft, en-US (2026-12-23)

Release checklist item 6 asks for a listing that follows [store-listing.md](../../docs/agents/store-listing.md). [store/listing/en-US.md](store/listing/en-US.md) now holds the draft title, short and long description, search terms, screenshot plan, Partner Center privacy labels, a claim-by-claim table with evidence and gates, and the owner checklist. Nothing is reserved, submitted or published. No app code changed.

Checks this run (text searches of the source, not runtime tests; recorded as `store-claims-source-review` in `evidence.json`):
- Web, socket, web-authentication, URI-launch and process-start APIs in `src/` and `shared/`: the only match is `StoreContext.GetDefault()` in `StoreReview.cs` (the Store review request, Store-signed installs). `libs/Foundry.Telemetry` is the only other network code found.
- Advertising, analytics and sign-in code in `src/` and `Directory.Packages.props`: none found.
- `File.Delete` in `src/`: one call, which removes the app's own temporary CSV after a failed export (`InvoiceReconciliation.cs`).
- Supplier memory: no in-app view or clear (no match for clear, forget or delete in `SupplierMemory.cs`).

Findings for owner review (each is in the listing's owner checklist):
1. The public site entry says "Offline invoice organizer for Windows" (`site/src/data/apps.ts`), ahead of the release-build offline check (checklist 3).
2. The name differs: `displayName` is "File Organizer" in `app.foundry.json`, while the site and the tracker say "Invoice Inbox". `store_identity` in `tools/foundry_msix.py` takes the Store package's display name from that field, so it must match the reserved name before a name is reserved.
3. The privacy list in store-listing.md omits the processor type, install channel and install identifier that telemetry.md and the site privacy page describe.
4. The site's memory bullet names only email and website. The app also uses VAT IDs and IBANs. This is incomplete, not wrong.

Not verified: the packaged dependencies; the release candidate's traffic with its endpoint allowed; a radios-off cold start; a standard user; Narrator; 150% and 200% scale; other high-contrast schemes; the CSV in a spreadsheet; the name and icon trademark or similarity search; the Partner Center labels.

Store: submitted with the first 17 apps on 2026-12-23 (PR #88). Submitted 2026-12-23; Store ID `9P4B0ZPH9GCH` (tracker). The Apps and games overview, read only on 2026-12-23, shows "Waiting to be released". The account exists (owner, 2026-12-23); the tracker records vetting as Pending on 2026-12-23 ([docs/STORE_ACCOUNT_SETUP.md](../../docs/STORE_ACCOUNT_SETUP.md)). Not verified live by this run.

Submitted listing check (2026-12-23, `store/listing.json`), for owner review. Proposed fixes, not applied: [store/listing-fixes-draft.md](store/listing-fixes-draft.md).
- 'Never deletes or overwrites a file': the app deletes only its own temporary CSV after a failed export. The claims table in the listing draft says 'invoices', not 'files'.
- 'Your documents are read on your PC and are never uploaded', 'no ads' and 'no account': the release-candidate outbound check (passed on 2026-12-24, see its section) and the packaged-dependency check are still open.
- 'Free': price is 'free' in `listing.json`. AGENTS.md lets agents choose free unless the app's docs say otherwise, and this app's docs describe a paid hypothesis that is untested. The owner should confirm the price.
- The public site phrase 'Offline invoice organizer for Windows' (`site/src/data/apps.ts`) is still live on main.
- The Store package display name comes from `displayName` ('File Organizer') in `app.foundry.json`, while the tracker lists 'Invoice Inbox'. Check that they match.
- 'Remembers suppliers by their email address or website' omits the VAT ID and IBAN keys. Incomplete, not wrong.

## Store claims and resubmission text (2026-12-24)

The owner asked to cancel certification and resubmit Invoice Inbox with the listing fixes in [store/listing-fixes-draft.md](store/listing-fixes-draft.md). Partner Center, read only on 2026-12-24: the product is "In certification" (submission 1, last modified 12/23/2026), and "Cancel certification" is available. Nothing was cancelled or submitted in this run.

Checks on origin/main 1ea55db (text reads and searches, not runtime tests; recorded in `evidence.json`):
- Invoice moves (filing, journal, undo) use `File.Move(..., overwrite: false)`. The only `File.Delete` removes the app's temporary CSV after a failed export. `SupplierMemory.cs` replaces only its own memory file. This supports "Never overwrites or deletes an invoice" (`store-claims-file-safety-and-supplier-keys`).
- `SenderKeys.From` keys suppliers by email address, web domain, tax or VAT ID and IBAN. This supports "tax or VAT ID, or IBAN" (same entry).
- `DocumentText.MaxPages` is 5. PDF pages and scanned images each get two Windows OCR passes. `MainWindow.xaml.cs` proposes a value only when both passes agree (`Agree`) and shows every OCR value for confirmation (`Prefill`). This supports "up to 5 pages" and the "For PDFs and scans" line (`pdf-page-limit-and-two-pass-ocr`).
- The restored NuGet closure of `FileOrganizer.App` has 17 packages, all Microsoft platform, build or .NET packages (`store-packaged-dependencies`). A text search of `src/`, `shared/`, `libs/` and `Directory.Packages.props` finds no advertising, analytics or sign-in code. This supports "no ads and no account" for the source and the dependency list. The published binaries and the MSIX contents were not inspected.

Still open for the Store text: "never uploaded". The release-candidate outbound check, with the telemetry endpoint allowed, passed on 2026-12-24 against a loopback test endpoint, which the owner decision of the same day allows (see the release-candidate section above). `store/listing.json` does not say "never uploaded", and the owner decides whether the sentence may be added.

Owner decisions still open: the package display name ("File Organizer" in `app.foundry.json`; "Invoice Inbox" in the tracker and Partner Center); the public site phrase "Offline invoice organizer for Windows"; the privacy declaration categories.

Resubmitted 2026-12-24 (PR [#95](https://github.com/streamentry/windows-foundry/pull/95), merged as `06b9a8a`). Partner Center, read after the owner signed in again: certification was canceled (In draft). The English (United States) listing was saved with the five changed text fields, and the saved description, short description and features were compared with `listing.json` on main. Properties: category Business, privacy answer Yes with the privacy policy URL, and the recording-and-broadcast declaration unticked (Partner Center says it applies only to games); the alternate-drive and OneDrive-backup declarations were left as they were. Packages: both packages Validated, Windows 10/11 Desktop ticked. Submission options: publish as soon as it passes; the runFullTrust reason matches `listing.json`. The product was submitted for certification and reads In certification (Submission 1, last modified 12/24/2026; submission `1152921505702806357`, the same submission ID as before). The certification result is pending.

## Confirm form in short and narrow windows (2026-12-24)
Release checklist item 4 gated the confirm form at 720 × 720 and 683 × 720 window sizes. Two sizes that small laptops and snapped windows produce were not gated: 640 px wide (a third of a 1920 px screen) and windows maximized on a 1366 × 768 or a 1280 × 720 screen, about 688 px and 640 px tall. This run measured them in the seven languages of `long-labels-locales.ps1` and fixed what failed.

Measured before any change: [run 51553395266](https://github.com/streamentry/windows-foundry/actions/runs/51553395266) (head 90ba39d, `long-labels-small-windows.ps1` as first written, GitHub's Windows runner, 96 dpi, the published x64 exe, the release layout):
- 640 × 720: six languages passed. el-GR failed: its Total box showed 47 of 59 px, and Skip reached the form column's right edge (pinned-row pixels differed from the background by 228 of 255).
- 720 × 688: all seven failed. The Total box was cut off by the field panel: 52 of 59 px visible in en-US, 34 of 59 px in the other six.
- 720 × 640: all seven failed. The Total box showed 4 px in en-US and none in the other six. Not gated; see below.

The title and the five fields need about 352 px of panel height at 6 px spacing. At 688 px the panel was 345 px (en-US) and 327 px (de-DE), because the regular 24 px margins and 8 px rows take the rest of the window.

Cause of the 640 px failure: the form column was 400 px wide. At a 640 px window the layout had a 624 px client area (the window's bounds include its frame; the column widths in every run match that). The column is what is left after the margins, the column spacing and the 160 px list minimum, and el-GR's Confirm and Skip need 418 px side by side.

Change (`MainWindow.xaml.cs`, `RootSizeChanged`; `MainWindow.xaml`, `ContentGrid` and `ConfirmFields`):
- Compact spacing when the client area is narrower than 660 px or shorter than 700 px: 12 px page margins and column spacing (from 24 and 16), 6 px rows (from 8), 4 px between fields (from 6).
- Regular spacing otherwise. The thresholds are client sizes, so a 720 px window is compact (its client area is under 700 px tall), and a 1024 px window is regular.

Runs on the way to the final state (all on `idea-loop/2026-12-24-invoice-inbox-small-windows`; each is a record, not a pass on the final head):
- [51554718487](https://github.com/streamentry/windows-foundry/actions/runs/51554718487) (head d678f72, 16 px margins, threshold 720): 720 × 688 passed in all seven languages. 640 × 720 passed in six; el-GR's Skip reached the column's edge, because the column was 416 px, not the 432 px that 16 px margins give on a 624 px client area.
- [51556236459](https://github.com/streamentry/windows-foundry/actions/runs/51556236459) (head 6460847, 12 px margins and column spacing, threshold 720): all gates passed. The 720 and 683 px gates ran compact too, because a 720 px window is under 720 px of client height.
- [51557641715](https://github.com/streamentry/windows-foundry/actions/runs/51557641715) (head 40b8eff, threshold 700 client px): all gates passed. The 720 and 683 px gates still ran compact, so the regular layout had no gate; the next run added one.
- [51558815669](https://github.com/streamentry/windows-foundry/actions/runs/51558815669) (head 50f30d7, final): all gates passed, below.

Result on the final head, [run 51558815669](https://github.com/streamentry/windows-foundry/actions/runs/51558815669), `tests/ui/layout-gates.ps1` in one job, exit 0:
- `long-labels-locales.ps1` at 720 × 720 and 683 × 720, compact: 14 of 14 (panels 393 to 411 px).
- `long-labels-small-windows.ps1` at 640 × 720 and 720 × 688, compact: 14 of 14 (panels 361 to 393 px).
- `long-labels-locales.ps1 -Widths 1024 -Height 800` (written as `long-labels-regular`), regular spacing: 7 of 7. The window reported 1024 × 788 after a request for 800 px, so the regular gate is measured at 788 px tall (panel 445 px).
- `narrow-window.ps1` (683 and 500 px) and `keyboard-only.ps1`: pass.

Not covered, still open in release checklist item 4:
- 720 × 640 (a 1280 × 720 screen maximized): not gated. It was measured only before the compact layout (above). It has not been re-measured with compact spacing; `long-labels-small-windows.ps1 -Sizes 720x640` runs it. Arithmetic, not a measurement: compact spacing adds about 34 px to the panel and takes about 10 px from the fields, which leaves the Total box short by roughly 10 to 30 px. Owner decision, 2026-12-24: scrolling is accepted at this height, so no layout change is planned for it. The fields scroll, and the layout keeps Confirm and Skip pinned below them (`MainWindow.xaml`). It stays not gated.
- Windows narrower than 640 px: not measured.
- Narrator speech order, 150% and 200% scale (the runner's display is fixed at 96 dpi), and the other high contrast schemes.

Trade-off for owner review: compact spacing gives 12 px page margins and column spacing at small sizes. The list keeps its 160 px minimum, so at 640 px it is 160 px wide and file names are trimmed sooner.

Local, this PC (final head 50f30d7): `foundry validate` passes (20 apps); `tools/tests` 48 OK; `foundry check file-organizer`: build 0 warnings and 0 errors, 155 core and 59 Windows tests pass, exit 0.

Store: the submitted build (In certification since 2026-12-24, see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)) predates this layout change. The listing text is unchanged, and the Store screenshots were not recaptured. Partner Center was not checked this run.

## Windows App Certification Kit, test package (2026-12-25)
Run [51668738996](https://github.com/streamentry/windows-foundry/actions/runs/51668738996) (`msix-package.yml`, test flavor, x64, commit 47ebe33) ran the Windows App Certification Kit (`tools/wack.ps1`) on the test package. Its `wack-report.xml` has 24 tests and the overall result is **PASS**. One optional test failed, "Blocked executables". Optional tests do not change the overall result. The same test failed again on the latest file-organizer test package, run [51733031553](https://github.com/streamentry/windows-foundry/actions/runs/51733031553) (commit ff3b4ec), with overall PASS and the same framework message; its app-exe messages name a different byte sequence, `CDb`, in place of `cMD`. The 2026-12-22 installed-package run also had an optional "General metadata correctness" failure; neither 2026-12-25 run showed it.

"Blocked executables" reports four messages:
- `Microsoft.WindowsAppRuntime.Bootstrap.dll` refers to `shell32.dll!ShellExecuteExW`. That file belongs to the Windows App SDK runtime the package depends on, not to app code.
- `FileOrganizer.App.exe` refers to `csI`, `cMD` (run 51668738996) or `CDb` (run 51733031553), and `MSBuild`. A case-insensitive scan of the exe's bytes (ASCII and UTF-16) finds these only inside longer data: `csI` in an encoding-name table (`csisolatin1`) and in binary data, `cMD` and `CDb` inside x64 code and binary data, `cmd` inside .NET globalization tables, and `MSBuild` inside CsWinRT generator text ("... MSBuild property is not being set ..."). The hit set changes between builds, which fits incidental byte matches. The scan is a substring check, not a review of call sites.
- A recursive search finds no `cmd`, `csi` or `MSBuild` in `apps/file-organizer/src`. The only mention in the app's compiled inputs is an XML doc comment in `libs/Foundry.Telemetry/FoundryTelemetry.cs`, and comments are not compiled into the exe.

Not fixed. The test is informational for the test flavor. Not verified: whether the Store's certification runs this test, and how it would weigh the messages. Owner decision: whether to change anything before a resubmission.

## ARM64 installed smoke test (2026-12-25)
Before this change the ARM64 test package was built in CI and never installed or launched. `msix-package.yml` now builds and signs the ARM64 update package in every test-flavor run. Job `smoke-arm64` runs on a `windows-11-arm` runner and calls `tools/msix-smoke.ps1`: it installs the base package, launches it, updates it to the next patch version, launches it again and uninstalls it. The package job keeps the signing key; the smoke job receives the packages, the public test certificate and the identity name only.

Result, file-organizer 0.1.0, test flavor, [run 51733031553](https://github.com/streamentry/windows-foundry/actions/runs/51733031553) (commit ff3b4ec): `smoke-arm64` passed. The report (`msix-smoke.json`) records Microsoft Windows 11 Enterprise 10.0.26200 and arch ARM64, and:
- both packages' signatures are valid;
- install: status Ok;
- launch 0.1.0.0: "Invoice Inbox" (pid 4868), responding after 2 s;
- update in place, 0.1.0.0 to 0.1.1.0;
- launch 0.1.1.0 (pid 2112), responding after 2 s;
- uninstall: no longer registered for this user.

The same run's x64 row passed `foundry check` (155 core and 59 Windows tests), the Windows App Certification Kit overall result, and its own install, launch, update and uninstall. The ARM64 row passed the same `foundry check`. Foundry CI passed on the same commit (run [51733038607](https://github.com/streamentry/windows-foundry/actions/runs/51733038607)).

Reference-counter on pull request #118, [run 51733038525](https://github.com/streamentry/windows-foundry/actions/runs/51733038525) (same commit): its ARM64 smoke test passed as well.

Earlier failure, fixed in the same PR: [run 51732146880](https://github.com/streamentry/windows-foundry/actions/runs/51732146880) (commit 2a976f3) reached the install step on the ARM64 runner and stopped there. `Add-AppxPackage` refused the Windows App Runtime package that the job pre-installed (`0x80073D06`): the image already had 2.7.2.0, which is newer than the 2.7.0.0 copy. The pre-install is now best effort (commit eeb76c7). The app installs against the runtime that is present, and if none is present the install step fails.

Limits: a GitHub-hosted `windows-11-arm` runner is a virtual machine, not a physical ARM64 device. The smoke test checks signatures, install, launch and responsiveness after 2 s. It runs no UI drive, so the kill, networking and outbound drives have not run on ARM64, and no socket was captured on ARM64. The package is signed with the temporary CI test certificate, not with the Store's certificate.

Store: no app code changed. The store flavor does not run the smoke job, and the store package build is unchanged. `tools/store_packages.py` now reports READY only when both smoke tests reach uninstall.

## ARM64 installed kill drive (2026-12-25)
The `drive` input of `msix-package.yml` now reaches the `smoke-arm64` job too, so `tools/msix-smoke.ps1 -Drive` runs a drive script against the installed ARM64 test package between its first launch and the in-place update ([PR #120](https://github.com/streamentry/windows-foundry/pull/120)). The first drive is `tests/ui/kill-mid-batch.ps1` (release checklist 2.2), the same drive the x64 installed package runs.

Result, file-organizer 0.1.0, test flavor, [run 51761658827](https://github.com/streamentry/windows-foundry/actions/runs/51761658827) (commit cb52b51, `workflow_dispatch` on branch `idea-loop/2026-12-25-invoice-inbox-arm64-kill`). The `smoke-arm64` job passed. Its smoke report (`msix-smoke.json` in artifact `msix-smoke-arm64-file-organizer-0.1.0`) records Microsoft Windows 11 Enterprise 10.0.26200 and arch ARM64, and:
- both packages' signatures are valid;
- install: status Ok;
- launch 0.1.0.0 responsive after 2 s;
- `installed drive kill-mid-batch.ps1`: exit 0;
- update in place, 0.1.0.0 to 0.1.1.0;
- launch 0.1.1.0 responsive after 2 s;
- uninstall: no longer registered for this user.

The drive's summary (`drive/kill-mid-batch.json`, same artifact) reports `passed` for 1,500 invoices in a synthetic inbox:
- the move was killed after 600 files had been filed, and recovery offered "Interrupted batch: 600 recoverable; 0 need manual review.";
- the undo was killed with 281 files filed and 1,219 at their original paths, and recovery offered "Interrupted batch: 281 recoverable; 0 need manual review.";
- the undo then finished, with all 1,500 at their original paths;
- a new batch filed all 1,500 ("Batch: 1,500 recoverable; 0 need manual review.") and its undo restored all 1,500.

After every step each file was at exactly one of its two paths with its original SHA-256; the drive fails the run otherwise. The journal was in the package's `LocalCache`, as in the earlier installed-package runs.

The same run's x64 installed package passed the same drive: its smoke report is `pass` and its drive summary is `passed` for 1,500 files (artifact `msix-test-file-organizer-0.1.0-win-x64`, Windows Server 2025 build 10.0.26100, AMD64).

Limits, to state with this result: a GitHub-hosted `windows-11-arm` runner is a virtual machine, not a physical ARM64 device. The package is signed with the temporary CI test certificate, not with the Store's certificate. The drive ran on the installed first version before the in-place update, so the update itself was not interrupted. Only `kill-mid-batch.ps1` has run on ARM64: the kill during invoice filing (`kill-mid-filing.ps1`) and the networking-blocked and outbound drives have not, and no socket was captured on ARM64.

Store: no app code changed, and the store flavor is unchanged. Checklist 2.2 stays open for the kill during invoice filing on ARM64 and for the Store-signed package.

## ARM64 installed kill during invoice filing (2026-12-25)
`tests/ui/kill-mid-filing.ps1` (release checklist 2.2, the filing path: renaming into `Filed\YYYY-MM` through the same journal) runs against the installed test package on both architectures, through `msix-package.yml` with `drive=apps/file-organizer/tests/ui/kill-mid-filing.ps1`. This run used `main` at 5941b3f, which carries no app code change since [PR #120](https://github.com/streamentry/windows-foundry/pull/120).

Result, file-organizer 0.1.0, test flavor, [run 51790488818](https://github.com/streamentry/windows-foundry/actions/runs/51790488818), `workflow_dispatch` on `main`: all three jobs passed. The ARM64 smoke report (`msix-smoke.json`, artifact `msix-smoke-arm64-file-organizer-0.1.0`) records Microsoft Windows 11 Enterprise 10.0.26200 and arch ARM64, and every step is ok:
- both packages' signatures are valid; install: status Ok;
- launch 0.1.0.0, responsive after 2 s;
- `installed drive kill-mid-filing.ps1`: exit 0;
- update in place, 0.1.0.0 to 0.1.1.0; launch 0.1.1.0, responsive after 2 s;
- uninstall: no longer registered for this user.

The drive summary (`drive/kill-mid-filing.json`) reports `passed` with no failure for 250 invoices in a synthetic inbox, and `supplierMemoryChanged: false`:
- filing was killed with 101 invoices filed and 149 at their original names; recovery offered "Interrupted batch: 101 recoverable; 0 need manual review.";
- the undo was killed with 41 filed and 209 at their original names; recovery offered "Interrupted batch: 41 recoverable; 0 need manual review.";
- the undo then finished, with all 250 at their original names;
- filing all 250 again was offered as "Batch: 250 recoverable; 0 need manual review.", and its undo restored all 250.

The x64 installed package in the same run passed the same drive: its smoke report is `pass` and its drive summary is `passed` for 250 invoices (artifact `msix-test-file-organizer-0.1.0-win-x64`, Windows Server 2025 build 10.0.26100, AMD64). Its kills fell at 102 and 44 filed, and recovery offered 102 and 44 with 0 for review.

After every step each invoice was at exactly one of its two paths with its original SHA-256; the drive fails the run otherwise. The journal was in the package's `LocalCache` on both architectures (the summary's `journal` path).

Limits, to state with this result: a GitHub-hosted `windows-11-arm` runner is a virtual machine, not a physical ARM64 device. The package is signed with the temporary CI test certificate, not with the Store's certificate. The drive ran on the installed first version before the in-place update, so the update itself was not interrupted. Power loss and disk write caching are not covered.

Store: no app code changed for this result, and the store flavor is unchanged. The kill during invoice filing now passes on the installed ARM64 test package (a virtual machine); checklist 2.2 stays open for the Store-signed package.

## ARM64 installed networking blocked (2026-12-25)
Checklist item 3 on the installed package, on ARM64: `tests/ui/networking-blocked.ps1` (every launch by the administrator) and `tests/ui/networking-blocked-installed-standard-user.ps1` (every launch by a temporary standard account, through the account's worker). Both run through `tools/msix-smoke.ps1 -Drive` in `msix-package.yml`, between the installed first version's first launch and the in-place update. The app's executable is blocked by a firewall rule before its first launch, and a `curl.exe` control proves the block first.

Runs (test flavor, file-organizer 0.1.0, installed, then updated in place to 0.1.1.0):
- [Run 51790681530](https://github.com/streamentry/windows-foundry/actions/runs/51790681530), head e6812f8: both drives exited 0 on both packages and both smoke reports passed. The admin and standard-user drives both wrote `networking-blocked.json`, so the second summary replaced the first. The kept summary is the standard-user one.
- [Run 51792513185](https://github.com/streamentry/windows-foundry/actions/runs/51792513185), head eeb6b20: the verification run after the fix below. Both smoke reports passed, both drives exited 0, and both summaries are kept, as `networking-blocked.json` (admin) and `networking-blocked-standard-user.json` (standard user). The product code is the same as `origin/main` 5941b3f; only the test drive changed.

Results, from the verification run's summaries:
- ARM64 (Windows 11 build 26200, arch ARM64), admin drive: passed. Control exits 0, 7 and 0, so the block stopped `curl.exe` and the restore let it through again; 6 of 6 suppliers in the handoff CSV; the rule removed.
- ARM64, standard user: passed. The control, made as the account, exits 0, 7 and 0; the app ran as the account; its profile did not exist before the worker's logon and was removed afterwards with the account; the journal was in the account's package `LocalCache`; 6 of 6 suppliers; the rules and the account removed.
- x64 (Windows Server 2025 build 10.0.26100), admin drive and standard-user drive: both passed with the same checks and numbers.

Standard-user activation: `IApplicationActivationManager` was refused for the account (0x80070520, no logon session), so `Invoke-CommandInDesktopPackage` started the app, as on x64 ([networking, installed x64](#networking-blocked-standard-user-installed-x64-test-package-2026-12-25)).

Kept framework: the Windows App Runtime package registered for the account stayed "in use" when the account was removed. On ARM64 that is the x86 build, 2.7.2.0. The summary records it under `keptForAccount`; it is not verified gone, the same open point as on x64.

The fix made in this run: the admin and standard-user drives both wrote `networking-blocked.json`, so a smoke run with both lost the admin summary. In standard-user mode the drive now writes `networking-blocked-standard-user.json`. Checked unelevated: it refuses with exit 1 before any change and writes that name. The outbound drives have the same pattern (`outbound-traffic.json` in both modes); they are not run together yet, so no change was made to them.

Limits, to state with this result: a GitHub-hosted `windows-11-arm` runner is a virtual machine, not a physical ARM64 device. The package is signed with the temporary CI test certificate, not the Store-signed package. The drive does not watch sockets, so there is no ARM64 socket result; the outbound drive has not run on ARM64.

Store: no app code change for the listing, and the Store version is unchanged. Checklist item 3 stays open for the signed package and for the outbound drive on ARM64.

## ARM64 installed outbound traffic (2026-12-25)
Checklist item 3.2 on ARM64: `tests/ui/outbound-traffic.ps1` (every launch by the administrator) and `tests/ui/outbound-traffic-installed-standard-user.ps1` (every launch by a temporary standard account, through the account's worker). Both run through `tools/msix-smoke.ps1 -Drive` in `msix-package.yml`, between the installed first version's first launch and the in-place update. The flow is the one in the 2026-12-23 section (read, OCR pre-fill of the first PDF's total, confirm, file, handoff CSV, undo, move, undo, idle), with the socket watcher and a positive control first.

Before this run, both outbound drives wrote `outbound-traffic.json`, so a smoke run with both kept only the second summary. Commit 20d8bfe makes the standard-user mode write `outbound-traffic-standard-user.json`, as `networking-blocked.ps1` does since eeb6b20. The admin mode and `outbound-release-candidate.ps1` are unchanged. No app code changed.

Run [51820467471](https://github.com/streamentry/windows-foundry/actions/runs/51820467471) (`msix-package.yml`, head 20d8bfe, test flavor, version 0.1.0, both drives): all three jobs passed (`package (win-x64)`, `package (win-arm64)`, `smoke-arm64`). Both smoke reports passed: signatures, install, launch, responsive, both installed drives, update in place to 0.1.1.0, launch, responsive, uninstall. Both summaries are kept in both packages. Foundry CI on [PR #122](https://github.com/streamentry/windows-foundry/pull/122) (run 51820437937) passed `Foundry required` on 20d8bfe.

Results, from `outbound-traffic.json` and `outbound-traffic-standard-user.json` in the run's artifacts:

| Package | Drive | Result | App sockets | Unexpected | Control sockets seen | Polls (mean poll) |
| --- | --- | --- | --- | --- | --- | --- |
| ARM64, Windows 11 build 26200 | administrator | passed | 0 | 0 | 2 | 1,660 (15.9 ms) |
| ARM64 | standard user | passed | 0 | 0 | 2 | 2,788 (15.9 ms) |
| x64, Windows Server 2025 build 26100 | administrator | passed | 0 | 0 | 3 | 1,455 (13.3 ms) |
| x64 | standard user | passed | 0 | 0 | 2 | 3,228 (13.2 ms) |

Details:
- OCR: the first PDF's total was pre-filled as 219.00, the expected value, on both ARM64 drives, so Windows OCR works on the ARM64 runner. Six invoices were confirmed and filed, the handoff CSV was saved, and filing, the move and both undo batches passed on each drive.
- Standard user on ARM64: the app ran as the account (`processUser`). The profile did not exist before the worker's logon (`profileBeforeFirstLaunch` false). `IApplicationActivationManager` was refused (0x80070520, no logon session), so `Invoke-CommandInDesktopPackage` started the app, as on x64. Startup took 858 ms as the administrator and 1,718 ms as a standard user on ARM64, and 826 ms and 3,957 ms on x64. The account and its profile were removed, and the app's registration for the account was removed.
- Kept framework: the Windows App Runtime framework registered for the account stayed registered. Removing it failed with 0x80073D19 ("a user was logged off") on both packages, the same open point as in the networking sections. It is not verified gone.
- The outbound summary does not record the journal folder, so this run does not show where the journal was. The networking summary did ([ARM64 installed networking blocked](#arm64-installed-networking-blocked-2026-12-25)).

Limits, to state with this result:
- The test flavor, signed with a temporary CI certificate trusted only during the run. It is not the signed or Store package.
- A GitHub-hosted `windows-11-arm` runner is a virtual machine, not a physical ARM64 PC. The standard account exists for one run, and its worker has no interactive logon session, so the shell's activation route is refused there.
- The test package has no telemetry endpoint, so no socket is expected. The watcher counts only sockets owned by the app's own process ids; child processes and DNS lookups are not counted, and a connection between two polls can be missed.
- This shows that a test-flavor build opens no socket on ARM64. It does not show what a telemetry-enabled build sends; the release-candidate check ([PRODUCT.md](#release-candidate-outbound-traffic-with-a-test-endpoint-2026-12-24)) covers that on x64.

Not covered, so item 3 stays open: the signed package, a physical ARM64 PC, and real OneDrive folders.

Local checks on this PC, 2026-12-26: `foundry validate` passes (20 apps); `tools/tests` 49 OK; `foundry check file-organizer` exits 0 (build 0 warnings, 0 errors; 155 core and 59 Windows tests pass; the Windows run took about 6 minutes); `foundry affected --base origin/main` lists `file-organizer`. The three changed drives parse with 0 errors under Windows PowerShell 5.1. No drive ran on this PC.

## Shared socket watcher (2026-12-26)

The outbound drive (`tests/ui/outbound-traffic.ps1`) carried its own copy of the IP Helper socket watcher. It now imports `tools/uitest/FoundryNetwork.psm1`, the watcher that local-ai-workbench's drive uses, so there is one watcher to review. The module gains `Unwatch-FoundryProcess` (additive; existing callers are unchanged).

Unchanged: the flow, the positive control, every check, the summary fields and the exit codes. One behaviour change: a watcher error found during teardown now fails the run (`Stop-FoundrySocketWatch` throws), where the copy only recorded it.

Verified on GitHub's Windows runner, branch `idea-loop/2026-12-26-invoice-inbox-shared-watcher` (head `0990953`):
- [ui-capture 51927084814](https://github.com/streamentry/windows-foundry/actions/runs/51927084814), published x64 exe, administrator drive (`outbound-traffic.ps1`): passed. The positive control saw both ends of its loopback connection; app sockets 0; unexpected 0.
- [ui-capture 51927469591](https://github.com/streamentry/windows-foundry/actions/runs/51927469591), published x64 exe, standard user (`outbound-traffic-standard-user.ps1`): passed. The app ran as the temporary account; app sockets 0; unexpected 0.
- [ui-capture 51927876805](https://github.com/streamentry/windows-foundry/actions/runs/51927876805), release candidate (`outbound-release-candidate.ps1`, telemetry values pointing at a loopback test endpoint): passed. 3 requests, 3 batches, 18 events; 4 app sockets, all to the test endpoint; unexpected 0.
- [msix-package 51927162003](https://github.com/streamentry/windows-foundry/actions/runs/51927162003), test flavor, both installed drives (`outbound-traffic.ps1` and `outbound-traffic-installed-standard-user.ps1`): all jobs passed. The x64 package job runs the x64 smoke test with both drives (app sockets 0 and unexpected 0 in both; the standard-user app ran as the temporary account). The ARM64 smoke job runs the same two drives on the installed ARM64 package (app sockets 0 and unexpected 0 in both). The smoke step exits non-zero on any failed step, drive included.

Local (this PC, 2026-12-26): `foundry validate` passes (20 apps); `tools/tests` 49 OK; `foundry affected --base origin/main` lists all 20 apps (the shared module changed); the three changed scripts and the module parse with 0 errors under Windows PowerShell 5.1. `foundry check file-organizer` was not run here: no app code changed, and the x64 and ARM64 package jobs above ran it (155 core and 67 Windows tests pass).

Not covered, so checklist item 3 stays open as before: the signed package, a physical ARM64 PC and a real OneDrive folder.

## Right-to-left and CJK layout (2026-12-26)

Checklist item 5 asks for right-to-left and CJK layout checked in the real UI. The app ships two right-to-left locales (ar-SA, he-IL) and four CJK locales (ja-JP, ko-KR, zh-CN, zh-TW). `tests/ui/layout-rtl-cjk.ps1` checks all six on GitHub's Windows runner:
- the confirm form, through `long-labels.ps1`, with four invoices read, at 720 x 720 and 683 x 720 (the release-gate widths) and at 1024 x 800 (the regular layout);
- the main window at 1024 x 800 with nothing read: every on-screen interactive control has an accessible name and lies inside the window. Its PNG is saved for review.

Found by the first run and fixed in the checks, not in the app. The first run ([51953174551](https://github.com/streamentry/windows-foundry/actions/runs/51953174551), commit e8146ee) failed the six right-to-left confirm-form runs (ar-SA and he-IL at three widths each). Right-to-left, the pinned row (Confirm and Skip) starts at the form's right edge, so Confirm reaches that edge by design. The left-to-right checks read that as a button cut off by the edge. The saved screenshots show every label whole inside its button, with the row aligned to the fields. `long-labels.ps1` now mirrors the two edge checks and the pixel band for right-to-left languages (ar, he, fa, ur). Left-to-right languages run the same checks as before (commit d555e15).

Verified on GitHub's Windows runner (`ui-capture.yml`, published x64 exe, 96 dpi):
- [51954068141](https://github.com/streamentry/windows-foundry/actions/runs/51954068141) (d555e15): `layout-rtl-cjk.ps1` passed, 24 of 24 runs (six languages, each with three confirm forms and one main window), no unnamed control and no control outside the window. Exit 0 in 85 s.
- [51954606643](https://github.com/streamentry/windows-foundry/actions/runs/51954606643) (63889f8): `layout-gates.ps1`, which now runs this drive between narrow-window and keyboard-only, passed with 58 PASS lines and no FAIL. The gates are the seven-language confirm forms at 720 and 683 px, the small windows, the regular 1024 x 800 layout, narrow-window, this drive and keyboard-only. The left-to-right gates ran against the edited shared `long-labels.ps1`. Exit 0 in 262 s.
- Local, this PC (2026-12-26): `foundry check file-organizer`: build 0 warnings and 0 errors; 155 core and 67 Windows tests pass. `foundry validate` passes (20 apps). `foundry affected --base origin/main` lists `file-organizer`. The drives parse with 0 errors under Windows PowerShell 5.1.

What the screenshots show. The agent read the PNGs of run 51953174551, which has the same app build as the passing runs. In ar-SA and he-IL the layout mirrors the left-to-right one: the form is on the left with its title and fields aligned to its right edge, the results list is on the right, and Confirm and Skip sit at the right end of the pinned row. Every label is whole inside its button. In ko-KR the help text scrolls under the pinned row, as the design allows, and both buttons are whole. This is the agent's reading of the images, not a human review.

Not verified: a person's review of the translations (checklist item 5 stays open); the launch-locale choice; physical right-to-left or CJK machines; the installed package in these locales; 150% and 200% scale (the runner is fixed at 96 dpi); fonts other than the runner's. The drive checks geometry and names, not wording. Persian and Urdu are not shipped, so the mirror rule covers them but no run tests them.

## 150% scale on the runner (2026-12-27)

Checklist item 4 asks for light, dark and high contrast at 100%, 150% and 200% scale. The runner's display was fixed at 96 dpi. This run asked whether a signed-in user can change the scale on it, through the display-config API that Settings uses (`tools/uitest/FoundryDisplay.psm1`; no administrator rights, no registry write).

What the runner allows:
- The first probe ([run 51981377248](https://github.com/streamentry/windows-foundry/actions/runs/51981377248), branch commit 867bb91) found the runner's display offering 100% and 125% only. Setting 150% was refused by the range check, so the app never launched. The second probe read the start mode as 1024 x 768.
- The second probe ([run 51981920839](https://github.com/streamentry/windows-foundry/actions/runs/51981920839)) listed 13 modes at 32 bits per pixel. The largest is 1920 x 1080; there is no 2560 x 1440 or 4K mode. It switched to 1920 x 1080 for the session (a test change first, then the change, nothing written to the registry). The range was then 100% to 175%. It set 150% and read it back. The published app reported 144 dpi, and its window, resized to 720 DIPs wide, had every confirm-form control inside the window with no unnamed control. 200% was refused, because the range stops at 175%. The original mode (1024 x 768) and scale (100%) were restored.
- So 200% cannot be measured on this runner: the largest mode it lists, 1920 x 1080, allows 175% at most, and the smaller modes allow less (125% at 1024 x 768). The read-only check on the owner's own PC (1920 x 1080 at 125%) gives the same range, 100% to 175%.

The gate, `tests/ui/dpi-scale.ps1`:
- switches the display to 1920 x 1080, sets 150%, runs `long-labels-locales.ps1 -ScalePercent 150` in the seven languages, and restores the scale and the mode in `finally` blocks;
- at 720 x 660 DIPs ([run 51982572258](https://github.com/streamentry/windows-foundry/actions/runs/51982572258), commit 03d28c0), the Total box was clipped by 8 DIPs (visible 77 of 89 px) in de-DE, el-GR, fr-FR and nl-NL, and passed in en-US, hi-IN and qps-ploc. At 150% the runner's taskbar leaves a 1008 px work area (1920 x 1008), so the compact size of the 100% gate, 720 x 688 DIPs, does not fit above it;
- at 720 x 670 DIPs (1080 x 1005 px, 2 px above the taskbar; [run 51983077534](https://github.com/streamentry/windows-foundry/actions/runs/51983077534), commit 841bf94), all seven languages pass. The app reports 144 dpi in each, the pinned row's pixel edge check reads 0.0 in de-DE, and the drive exits 0 in 34 s. Summaries: `<Out>\150\<language>\720\long-labels.json`.
- The agent read the de-DE screenshot at 150%: every control is whole, the text is sharp, the Total box shows 1234.56 in full, and Confirm and Skip sit below the fields. This is the agent's reading of the image, not a human review.

Shared gate changes: `long-labels.ps1` and `long-labels-locales.ps1` gain `-ScalePercent` (default 100). At 100% every threshold, margin and size keeps its value. The gate now also checks that the app reports 96 x scale / 100 dpi, so a run on a display at another scale fails with that message rather than testing the wrong size.

Not verified, and still open in checklist item 4:
- 200% scale. An owner check on a display that allows 200% is needed, for example a 2560 x 1440 display; its taskbar leaves about 672 DIPs there, so run it with `-Height 670`: `long-labels-locales.ps1 -Exe <FileOrganizer.App.exe> -Widths 720 -Height 670 -ScalePercent 200`.
- 175%, the runner's largest scale: the window would be about 569 DIPs tall, where the fields scroll, so it is not gated.
- The compact 720 x 688 size at 150% (it needs the taskbar hidden; not done).
- Light, dark and high contrast at 150% (`themes.ps1` runs at 96 dpi only).
- Narrator speech order (unchanged).
