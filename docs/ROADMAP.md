# Durable progress

## P0 — foundation
- [x] Root SDK/package policy, manifest schema, app isolation, solution generator, conservative transitive graph, shard planning and regression tests authored.
- [x] Reference WinUI app and pure .NET core with behavioral tests authored.
- [x] Affected CI and unsigned tag-driven AOT candidate workflow authored.
- [ ] Confirm actual Linux CLI tests, Windows x64 build, WinUI launch, both AOT publishes, runner prerequisites and timing; record run links.
- [ ] Verify NuGet lock files for all build inputs; enforce locked restore after generating and checking in real locks on Windows. Pin third-party actions to reviewed immutable SHAs.

## P1 — production canary, before app #2 ships
- [ ] Add real UI smoke, coverage/mutation, accessible UI, original assets and localization resources.
- [ ] Configure Azure Artifact Signing; implement Velopack, signing and update/rollback qualification, WinGet manifest PR; verify package signatures, SBOM and provenance.
- [ ] Add tray template with tested lifecycle, optional Rust template with tested C ABI and native runtime packaging; add MSIX adapter only when necessary.
- [ ] Create platform canary release and verify telemetry-free offline behavior and install/update tests.

## P2 — measured scaling
- [ ] At 20 apps: optimize dependency closure cache and shard balance from measurements; version shared APIs.
- [ ] At 100 apps: load-test fanout and cost; build a catalog from manifests and evidence.
- [ ] At 500 and 1,000 apps: enforce platform rings, release throughput budgets, ownership and maintenance tiers.
- [ ] Retire unmaintainable or duplicate products gracefully. Real users and quality matter more than count.

Stop conditions: no expansion until canary passes; no release if any required gate or signing/installer check fails. No claims of Windows validation without a real run.


## Product P0 — File Organizer / Invoice Inbox
- [x] Labeled text invoice review source and evidence flags.
- [x] Generic category-move journal and latest-batch recovery source; regression tests authored.
- [ ] Verify Windows CI, x64/ARM64 AOT, actual process termination at each intent/rename/finish/restore boundary, disk-full and permission/junction behavior; record actual evidence.
- [x] Reconciliation manifest/export, exact duplicate evidence, PDF text and scan review; then invoice-specific approved naming through journal (2026-12-15: confirm form, Filed\YYYY-MM renaming through the write-ahead journal, handoff CSV; UIA drive on a 5-file inbox).
- [ ] Observe five real bookkeepers, benchmark current monthly handoff against incumbent, and assess 30% time improvement and zero data loss before expanding automation.


Invoice reconciliation follow-up: read-only bounded fingerprint/review snapshot, duplicate-vs-identity conflict flags and new-file CSV export implemented in source with tests. Verify CI and spreadsheet interoperability; page-level PDF text/OCR, manual review approvals and invoice-specific naming remain open.

Invoice Inbox OCR slice (2026-12-15): local PDF/scan reading (Windows.Data.Pdf + Windows.Media.Ocr, two-pass agreement) with page/row evidence, precision rules, and a same-invoice-other-file flag. Measured: OCR values are pre-filled for confirmation, never auto-accepted (an auto-proposal gate failed on the CI runner OCR build and a fresh held-out font); pre-fill accuracy 1,304/1,310 on this PC. Next: real anonymised supplier invoices, skewed phone scans, per-item approval, journaled invoice naming, then a timed comparison against File Juggler/File Arbor plus spreadsheet with five bookkeepers.