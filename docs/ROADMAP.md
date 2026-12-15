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
- [ ] Reconciliation manifest/export, exact duplicate evidence, PDF text and scan review; then invoice-specific approved naming through journal.
- [ ] Observe five real bookkeepers, benchmark current monthly handoff against incumbent, and assess 30% time improvement and zero data loss before expanding automation.


Invoice reconciliation follow-up: read-only bounded fingerprint/review snapshot, duplicate-vs-identity conflict flags and new-file CSV export implemented in source with tests. Verify CI and spreadsheet interoperability; page-level PDF text/OCR, manual review approvals and invoice-specific naming remain open.

## Microsoft Store release path
- [x] Inventory the 19 app projects: 18 prototype products, one internal canary, no MSIX manifests, Store identities or app artwork.
- [ ] Reserve the first qualified product in Partner Center and record its assigned package identity; no reservation or account identity values have been provided for this task.
- [ ] Implement a separate MSIX Store adapter and prove x64/ARM64 package creation, installation, update and data migration on Windows.
- [ ] Finish the first product's product, accessibility, privacy, security, artwork and listing gates; `file-organizer` remains a prototype.
- [ ] Submit the canary, pass certification, verify its public listing and Store-managed update, then proceed one product at a time.

Do not bulk-submit prototypes. `theme-schedule` remains commercial HOLD and `reference-counter` remains internal unless their documented gates and status are explicitly changed.
