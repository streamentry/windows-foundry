# 5. Invoice Inbox

State: local PDF/scan extraction slice implemented and measured on synthetic fixtures 2026-12-15; confirm, journaled filing and handoff CSV added the same day (see apps/file-organizer/PRODUCT.md); real-invoice and incumbent benchmarks not done. Reviewed 2026-12-12. Original product identity: file-organizer.

## Target customer
Bookkeepers and small businesses with recurring PDF inboxes

## Verified baseline
File Juggler extracts document dates; File Arbor already handles content-based PDF renaming, including OCR according to its vendor guide, and offers history/undo. A free Download Organizer also claims previews, undo and cloud-only handling.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://www.filejuggler.com/organize-documents-by-their-content/use-dates-in-documents-to-move-and-rename-files/
- https://filearbor.com/blog/rename-pdf-files-based-on-content
- https://filearbor.com/
- https://www.reddit.com/r/windowsapps/comments/1xqygtj/i_made_a_free_open_source_app_that_organizes_your/

## Job and proposed advantage
Turn an invoice inbox into a reconciled, reviewable monthly handoff, not just sorted folders.

## Complete minimum workflow
Extract supplier/date/invoice ID/total with page evidence; group exact document duplicates and flag conflicting invoice identities; review only ambiguous items; simulate proposed names; journal approved same-volume moves; generate CSV reconciliation including skipped/unreadable items. Never infer missing values as facts; no automatic deletion or accounting advice.

## Comparative benchmark and release gate
Synthetic 300-document corpus, mixed date/currency conventions, scans, duplicate IDs and malformed PDF; >=99% precision among auto-proposed required fields, all ambiguities routed to review, zero lost/overwritten files, crash recovery tested at each journal boundary. Compare optimized File Juggler/File Arbor plus spreadsheet. Gate 30% less end-to-end review time.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: rename invoice PDFs by invoice number Windows; organize invoices offline; invoice document reconciliation.

Free manual review, manifest, undo and local export; test $29.99 for watched inboxes and reusable vendor templates; no paid safety.

## Stop condition
Kill invoice-specific wedge if five bookkeepers have no repeatable inbox pain or competitors match the handoff.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
