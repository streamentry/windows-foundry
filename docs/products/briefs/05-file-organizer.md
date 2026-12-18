# 5. Invoice Inbox

State: local PDF/scan extraction slice implemented and measured on synthetic fixtures 2026-12-15; confirm, journaled filing and handoff CSV added the same day (see apps/file-organizer/PRODUCT.md); real-invoice and incumbent benchmarks not done. Desk research refreshed 2026-12-18. Original product identity: file-organizer.

## Target customer
Bookkeepers and small businesses with recurring PDF inboxes

## Published competitor claims (desk research 2026-12-18)
These are current vendor/project claims, not installed-product results. Recheck versions and run the same task and fixture before making a superiority claim.

- File Juggler's vendor news lists version 3.1.10, released 2026-12-05. Its documentation describes rules that monitor selected folders and use document contents. The vendor offers a full-feature 30-day trial and says a license includes future upgrades; its purchase page sends buyers to FastSpring, so record the live checkout price during the hands-on comparison. Its FAQ says image-only scanned PDFs need a separate OCR program first. Installed for comparison on 2026-12-18 (signed by Bitvaerk, 30-day trial): a rule watching the synthetic test inbox was created and saved disabled. The content-variable dialog ("Variables…") did not open under automated input, so no File Juggler run, timing or result exists yet.
- File Arbor's vendor pages describe text and value rules for PDFs, Word documents and scans, generated folder/name patterns, file previews before a run, and history with per-item undo. Its homepage displays version 1.4; a vendor comparison page reports 1.4.3 for December 2026, so record the installed Store version during the comparison. The vendor links a Microsoft Store listing (product ID `9NK7GWMPCSFD`) and says its Store build omits the Run Command action; the listing is JavaScript-rendered and its current review sample is not recorded. The free tier is limited to one watched folder, two rules, 100 files on day one then 20 a day; Pro adds document values and scans. Its price is inconsistent on the vendor's own pages: on 2026-12-18 the pricing page listed $9.99 one-time with a 30-day refund, while a sale banner showed a $24.99 regular price and the blog said $24.99 once; record the live checkout price during the comparison. This covers much of the proposed generic organizing and extraction work.
- Download Organizer's latest GitHub release is v0.2.0 (released 2026-11-14). Its release notes describe preview, conflict review, skip/keep rules and safe undo; v0.2.0 adds File Explorer folder entry points and searchable history. This raises the bar for a free, review-first general organizer.
- DropIt remains a free, portable alternative. Its official site lists v8.5.1 and shows last update `10/02/2018` (date order not stated), with filters for names, properties, contents and regular expressions plus 21 actions. Its age and behavior need an installed check before excluding it from the benchmark.

The invoice-specific hypothesis has to win through a monthly reconciliation handoff: field-level source evidence, exact duplicate grouping, conflicting invoice-identity review and a CSV containing unreadable/skipped items. None of those advantages is yet demonstrated against the competitors. Current code handles labeled UTF-8 text only and does not implement the complete PDF/OCR workflow below.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://www.filejuggler.com/organize-documents-by-their-content/use-dates-in-documents-to-move-and-rename-files/
- https://www.filejuggler.com/news/
- https://www.filejuggler.com/faq/trial-and-licensing/
- https://filearbor.com/blog/rename-pdf-files-based-on-content
- https://filearbor.com/
- https://filearbor.com/download
- https://filearbor.com/docs
- https://filearbor.com/blog/windows-file-organizer-software
- https://apps.microsoft.com/detail/9nk7gwmpcsfd
- https://github.com/thonyydev/DownloadOrganizer/releases
- https://www.dropitproject.com/index.php
- https://www.reddit.com/r/windowsapps/comments/1xqygtj/i_made_a_free_open_source_app_that_organizes_your/

## Job and proposed advantage
Turn an invoice inbox into a reconciled, reviewable monthly handoff, not just sorted folders.

## Complete minimum workflow
Extract supplier/date/invoice ID/total with page evidence; group exact document duplicates and flag conflicting invoice identities; review only ambiguous items; simulate proposed names; journal approved same-volume moves; generate CSV reconciliation including skipped/unreadable items. Never infer missing values as facts; no automatic deletion or accounting advice.

## Comparative benchmark and release gate
Synthetic 300-document corpus, mixed date/currency conventions, scans, duplicate IDs and malformed PDF; >=99% precision among auto-proposed required fields, all ambiguities routed to review, zero lost/overwritten files, crash recovery tested at each journal boundary. Compare optimized File Juggler/File Arbor plus spreadsheet. Gate 30% less end-to-end review time.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Bookkeeper observation protocol (not run)
1. Recruit five bookkeepers who personally complete a recurring invoice handoff. Ask about the last completed month before showing a prototype; map the actual steps, tools, volume, exceptions and handoff artifact. Do not lead with the proposed solution.
2. Use a synthetic 30-document task for observation. Do not request or copy client invoices, account numbers or supplier identities. Record a session only with consent, and use synthetic data in any recording.
3. After the 300-document safety corpus passes and the candidate implements the complete workflow, compare it with each participant's best reasonable File Juggler or File Arbor setup plus their spreadsheet. Alternate tool order and use the same fixture and hardware. Record installed versions, configuration, task time, manual touches, corrections, unresolved items and handoff quality.
4. Continue only if at least four of five participants finish the task, there are zero severe safety failures, and the candidate is at least 30% faster at the median or demonstrates a verified material outcome gap over the strongest tested option. One lost or overwritten file blocks release. If five bookkeepers do not have recurring inbox pain, or a competitor already completes the handoff, stop or change the product hypothesis.

No participant sessions, installed competitor comparison, timing results or payment signal have been collected. This plan does not establish demand or product superiority.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: rename invoice PDFs by invoice number Windows; organize invoices offline; invoice document reconciliation.

Free manual review, manifest, undo and local export; test $29.99 for watched inboxes and reusable vendor templates; no paid safety.

## Stop condition
Kill invoice-specific wedge if five bookkeepers have no repeatable inbox pain or competitors match the handoff.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
