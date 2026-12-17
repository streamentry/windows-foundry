# Durable progress

## Long-tail portfolio plan

Target **500 distinct maintained experiences across four Foundries** over a provisional 24–36 months. Track experiences, supported binaries and store listings separately. Count each standalone experience or substantive suite activity once. Exclude suite shells, ports, localizations, reskins and prototypes. Keep stable IDs and a parent listing for every activity.

| Portfolio | Planning allocation |
| --- | ---: |
| Game Foundry | 250 (100 card and board, 100 word and logic, 50 other accessible games for older adults) |
| App Foundry | 150 (100 everyday utilities, 50 professional and field tools) |
| Mac Foundry | 50 |
| Windows Foundry | 50 |

Revisit the mix at **100, 250 and 500** maintained experiences. Start with 60% of effort on distinct search opportunities, 25% on proven winners and 15% on premium professional experiments. Treat these as adjustable budgets. Protect maintenance time first and retain existing product gates.

### Next release cycle

- [ ] Week 1. Inventory each listing, audience, closest sibling, distinct interaction, release owner and annual upkeep. Classify as standalone, suite candidate, existing feature or hold. Review the highest-overlap group first.
- [ ] Week 2. Prototype a shared search and document preview experience for Evidence Search and Private Document Desk. Preserve live listings while evaluating the alternative.
- [ ] Before every release. Attach the [design, artwork and review evidence](../AGENTS.md#product-specific-design-and-store-art) to the release record. Require a product-specific design brief, comparison captures, localized asset review and a working native review flow or documented channel exception. Mark gaps pending and block release until resolved.
- [ ] Monthly. Track hours per binary, store submissions and rejections, repeat use, organic acquisition, ratings and revenue after support costs. Compare both activity-level engagement and listing-level reach. Do not count the same person twice when reporting unique MAU. If deduplication is unavailable, report summed title MAU explicitly.

### First ASO experiments

These are proposals for review. Confirm current listings before editing. Localize for actual search language in each market.

| Product | Candidate or baseline | Test |
| --- | --- | --- |
| File Organizer | “File Organizer” | Retain the name. Test “Organize invoices offline” in the short description after the invoice workflow passes review. |
| Private Dictation | “Private Dictation Offline” | Compare with the existing name only after model setup and disconnected insertion work on supported hardware. |

### First 90 days and checkpoint decisions

1. **Days 1–30.** Inventory live listings with first availability date, territory, channel, title history and primary intent. Separate launch days 1–7 and 8–14 from days 15–30. Include zero-download days. Keep incomplete windows pending.
2. **Days 31–60.** Compare two full weeks before and after one approved metadata change in one locale, using an unchanged comparable listing to check seasonal effects. Record search impressions, first-time organic downloads, conversion and completion of the core task. Separate paid, browse and referral traffic where available. Treat aggregate lifts as directional evidence. They cannot identify the exact query.
3. **Days 61–90.** Compare mature D7 and D30 return, lifetime revenue estimates per download, actual net proceeds, support hours and contribution after maintenance. Mark unavailable metrics unknown. Retain title changes only when acquisition improves without material loss of activation or retention. Revert harmful changes and extend inconclusive trials.

At each checkpoint report mean and median daily organic first downloads per title in days 15–30 (16 days), by release cohort, store and category. Below 0.3 on average, pause that category and diagnose visibility. From 0.3 to under 1, improve listings. From 1 to under 3, continue limited trials. At 3 or more across two mature cohorts, consider expansion if the median also improves and expected contribution covers upkeep. At 5 or more, prioritize proven titles. Check for displaced installs in sibling products. Judge low-volume professional tools by paid demand and contribution as well. At 500, review what to maintain, combine or retire.

## Offline-first priorities

Use File Organizer / Invoice Inbox as the first product test. Keep each app independently installable and runnable. A shared service outage must never block local file operations. Defer additional products until both the platform canary and the existing product evidence gates pass.

## P0 — foundation
- [x] Root SDK/package policy, manifest schema, app isolation, solution generator, conservative transitive graph, shard planning and regression tests authored.
- [x] Reference WinUI app and pure .NET core with behavioral tests authored.
- [x] Affected CI and unsigned tag-driven AOT candidate workflow authored.
- [ ] Confirm actual Linux CLI tests, Windows x64 build, WinUI launch, both AOT publishes, runner prerequisites and timing; record run links.
- [ ] Verify NuGet lock files for all build inputs; enforce locked restore after generating and checking in real locks on Windows.
- [x] Pin GitHub Actions used by the CI, candidate-release and MSIX workflows to reviewed immutable commit SHAs; keep version tags in comments for Dependabot updates.

## Offline release checks

- [ ] Test signed x64 and ARM64 Native AOT packages on clean Windows systems. Block outbound traffic before launch, then repeat with an unreachable update endpoint and a standard user account.
- [ ] Review synthetic invoices from local disk, flag duplicates and verify the CSV independently. Once journaled moves are enabled, interrupt a move, restart, undo and compare file hashes and paths. Treat unavailable cloud placeholders as unavailable, never as empty files.
- [ ] Reconnect with optional services disabled. Inspect outbound requests during launch, use and recovery. Check for delayed uploads and unexpected endpoints. Record build, OS, hardware, setup, fixture, expected and observed results, network evidence and blockers in PRODUCT.md. Retest failures before release.

## P1 — production canary, before app #2 ships
- [ ] Add real UI smoke, coverage/mutation, accessible UI, original assets and localization resources.
- [ ] Configure Azure Artifact Signing; implement Velopack, signing and update/rollback qualification, WinGet manifest PR; verify package signatures, SBOM and provenance.
- [ ] Add tray template with tested lifecycle and optional Rust template with tested C ABI and native runtime packaging.
- [x] Add a separate MSIX distribution adapter for the requested Microsoft Store path; use it only after each app passes its product and release gates.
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

## Microsoft Store release path

- [x] Inventory 19 executable projects: 18 prototype products and one internal canary. Eighteen apps have package logo files under `store/assets`; `theme-schedule` remains HOLD without Store art. No app has a Partner Center identity or app-specific Store manifest, and no product manifest selects MSIX yet.
- [x] Record the owner's Company Partner Center account choice and prepare the current enrollment and verification checklist in `docs/STORE_ACCOUNT_SETUP.md`.
- [ ] Owner completes Company Partner Center enrollment and verification, then confirms Apps & Games access.
- [x] Implement the fail-closed MSIX adapter (`foundry.py msix`, test/store flavors). Store flavor requires app status `beta`/`ready`, explicit `msix` packaging, Partner Center identity values and app artwork; test identity and assets cannot be uploaded.
- [x] PR #16 head `e158cfb`: CI run 50114778510 built test-flavor Native AOT MSIX packages for win-x64 and win-arm64 after the app-icon and WinUI publish-resource changes. Build evidence only; the AOT packages were not installed or launched.
- [x] PR #16 head `e158cfb`: Foundry CI run 50114778534 passed all 21 jobs, including validation/tool checks and all 19 app build/test shards.
- [ ] Repeat the x64 JIT install/launch/update/uninstall smoke test against the current mainline; its previous pass predates the app-icon and WinUI publish-resource changes.
- [ ] Install-test the current AOT package on Windows x64 and ARM64; verify app workflows, Store-managed updates, offline use, local-data handling and migration where applicable.
- [ ] Finish `file-organizer` product, design, accessibility, privacy, security and comparative gates before reserving its name or setting a Store identity. It remains a prototype.
- [ ] Complete listing copy, localized metadata, screenshots from the shipping build, markets and age rating for each qualified product; submit one app at a time and record certification plus listing URL.

Do not mark a prototype as published or silently omit it from the portfolio tracker. `theme-schedule` is commercial HOLD and `reference-counter` is internal until their documented status gates change.
