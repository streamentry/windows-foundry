# Durable progress

## Offline-first priorities

Use File Organizer / Invoice Inbox as the first product test. Keep each app independently installable and runnable. A shared service outage must never block local file operations. Defer additional products until both the platform canary and the existing product evidence gates pass.

## P0 — foundation
- [x] Root SDK/package policy, manifest schema, app isolation, solution generator, conservative transitive graph, shard planning and regression tests authored.
- [x] Reference WinUI app and pure .NET core with behavioral tests authored.
- [x] Affected CI and unsigned tag-driven AOT candidate workflow authored.
- [ ] Confirm actual Linux CLI tests, Windows x64 build, WinUI launch, both AOT publishes, runner prerequisites and timing; record run links.
- [ ] Verify NuGet lock files for all build inputs; enforce locked restore after generating and checking in real locks on Windows. Pin third-party actions to reviewed immutable SHAs.

## Offline release checks

- [ ] Test signed x64 and ARM64 Native AOT packages on clean Windows systems. Block outbound traffic before launch, then repeat with an unreachable update endpoint and a standard user account.
- [ ] Review synthetic invoices from local disk, flag duplicates and verify the CSV independently. Once journaled moves are enabled, interrupt a move, restart, undo and compare file hashes and paths. Treat unavailable cloud placeholders as unavailable, never as empty files.
- [ ] Reconnect with optional services disabled. Inspect outbound requests during launch, use and recovery. Check for delayed uploads and unexpected endpoints. Record build, OS, hardware, setup, fixture, expected and observed results, network evidence and blockers in PRODUCT.md. Retest failures before release.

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

## App icons and defects found while wiring them (2026-12-17)
- [x] 18 apps embed their icon, show it in the window, and have package logos in `store/assets/`. All 19 apps build and pass tests locally; each window was launched on x64. Quiet Theme has no art while on HOLD.
- [x] Published apps crashed at launch because the app's `.pri` and `.xbf` files were left out. Fixed 2026-12-18 with `EnableMsixTooling` in `Directory.Build.props`. `foundry.py publish` now requires the `.pri` and launches the app when the host can run it. All 19 win-x64 Native AOT builds passed that check locally.
- [ ] Build and launch-check win-arm64: not linked locally (no ARM64 C++ tools) and never launched on ARM64 hardware.
- [x] Apps were not DPI-aware and blurred above 100% scaling. Fixed 2026-12-18 with PerMonitorV2 in `shared/app.manifest`; path-lens now reports 144 DPI at 150% and loads 24 and 48 px icons. 100%, 200% and moving between monitors are not checked.
- [ ] At the default window size, fields are cut off or hidden in Marketplace Delivery Converter, API Regression Capsule, Photo Rescue, Document Change Evidence, Bilingual Dictation, Document Finder, Command Doctor, Bug Report Capsule and Project Recovery. Seen at 150%; the converter does the same without the DPI change. Set a suitable initial size or make the form scroll.
- [ ] Check icons in the real taskbar, Start menu and an installed package.
