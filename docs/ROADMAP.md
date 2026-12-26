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
- [ ] Before every release. Attach the [design, artwork and review evidence](agents/design-and-art.md#product-specific-design-and-store-art) to the release record. Require a product-specific design brief, comparison captures, localized asset review and a working native review flow or documented channel exception. Mark gaps pending and block release until resolved.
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

## Release focus

First priority: make all 250 apps in [ideas/top-250.md](../ideas/top-250.md) ready for Microsoft Store review, in rank order, starting with Invoice Inbox ([checklist](releases/file-organizer.md)). See [what ready means](agents/product-selection.md#first-priority-250-apps-ready-for-store-review).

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
- [ ] Create platform canary release and verify offline behavior (usage statistics queue and send later; nothing else leaves the PC) and install/update tests.

## P2 — measured scaling
- [ ] At 20 apps: optimize dependency closure cache and shard balance from measurements; version shared APIs.
- [ ] At 100 apps: load-test fanout and cost; build a catalog from manifests and evidence.
- [ ] At 500 and 1,000 apps: enforce platform rings, release throughput budgets, ownership and maintenance tiers.
- [ ] Retire unmaintainable or duplicate products gracefully. Real users and quality matter more than count.

Stop conditions: no expansion until canary passes; no release if any required gate or signing/installer check fails. No claims of Windows validation without a real run.


## Product P0 — File Organizer / Invoice Inbox
- [x] Labeled text invoice review source and evidence flags.
- [x] Generic category-move journal and latest-batch recovery source; regression tests authored.
- [ ] Verify Windows CI, x64/ARM64 AOT, actual process termination at each intent/rename/finish/restore boundary and disk-full behavior; record actual evidence. (2026-12-19: junction, permission-denied, file-in-use and read-only cases pass on real NTFS in `NtfsEdgeCaseTests`; files not on this PC (Offline/recall attributes) are never read or moved, `CloudPlaceholderTests`; see PRODUCT.md. Real process kill at every journal boundary with recovery from another process passes in `ProcessKillTests`. 2026-12-20: the published x64 app killed through its window mid-move and mid-undo recovers every file after relaunch, `tests/ui/kill-mid-batch.ps1`, 3 runs; killed during invoice filing and its undo, it recovers every invoice, `tests/ui/kill-mid-filing.ps1`, 3 runs. 2026-12-22: the x64 test MSIX installed on GitHub's runner passed `tests/ui/kill-mid-batch.ps1` and `tests/ui/kill-mid-filing.ps1` through `tools/msix-smoke.ps1 -Drive`, 3 runs; see PRODUCT.md. 2026-12-23: disk full on a 64 MB NTFS volume passes on the published x64 exe (`tests/ui/disk-full.ps1`, runs 51121911148 and 51124412013) and on the installed x64 test package (run 51124427040): a refused write, 4 of 12 invoices filed with 8 held back, the handoff export refused with no partial file, undo restored every invoice on the full volume, and filing, export and undo all passed once space returned. The category Move on a full volume passes on the published x64 exe and the installed x64 test package (`tests/ui/category-move-full.ps1`, runs 51174553931 and 51174578305, 2026-12-23): with names of about 125 characters none of 12 files moved and each row gives the reason; with space freed all 12 moved and were undone. Open: the OneDrive client itself (real Cloud Files placeholders seen from the app's process pass, 2026-12-26, PRODUCT.md "Real cloud placeholders seen by the app"). 2026-12-25: the ARM64 test package installs, launches, updates and uninstalls on a GitHub `windows-11-arm` runner (`smoke-arm64` in `msix-package.yml`, run 51733031553); `tests/ui/kill-mid-batch.ps1` passed on the installed ARM64 test package (run 51761658827, 2026-12-25, PRODUCT.md "ARM64 installed kill drive"); `tests/ui/kill-mid-filing.ps1` passed on the installed ARM64 test package and on the installed x64 package in the same run (run 51790488818, 2026-12-25, PRODUCT.md "ARM64 installed kill during invoice filing").)
- [x] Reconciliation manifest/export, exact duplicate evidence, PDF text and scan review; then invoice-specific approved naming through journal (2026-12-15: confirm form, Filed\YYYY-MM renaming through the write-ahead journal, handoff CSV; UIA drive on a 5-file inbox).
- [ ] Offline and outbound-traffic evidence (release checklist item 3). 2026-12-20: the published x64 app built without telemetry values opened no socket during launch, invoice filing, CSV export, undo, restart and idle, `tests/ui/outbound-traffic.ps1`, 4 runs; a control build with an unreachable telemetry endpoint is caught. 2026-12-22: networking blocked before launch passes on the installed x64 test package (`tests/ui/networking-blocked.ps1`, run 51069832368; a curl.exe control proves the firewall block first). 2026-12-23: no socket on the installed x64 test package during launch, filing, export, undo, move, restart and idle (`tests/ui/outbound-traffic.ps1`, run 51217613175; the published exe on the same runner, run 51217607730). 2026-12-23: PDF and scanned invoices read through Windows OCR, no socket on the published exe (run 51255056257) or the installed x64 test package (run 51255061333). 2026-12-24: networking blocked before launch, with every launch made by a temporary standard account, passes on the published x64 exe (`tests/ui/networking-blocked-standard-user.ps1`, run 51483155630; the account's profile did not exist before its first launch). 2026-12-24: the published x64 exe, run as a temporary standard account, opened no socket through the same flow (`tests/ui/outbound-traffic-standard-user.ps1`, run 51516803819); the default path, re-run after the restructure, passes on the published exe (run 51517999534) and the installed x64 test package (run 51518028625). Owner decision, 2026-12-24: a test-endpoint control counts as the "never uploaded" gate, so the release candidate with its telemetry endpoint allowed may be checked against a test endpoint (never the real endpoint or key). Passed 2026-12-24: the release candidate with its telemetry endpoint allowed, checked against a loopback test endpoint (`tests/ui/outbound-release-candidate.ps1`, runs 51599019936 and 51599709518; PRODUCT.md). 2026-12-24: a standard user on the installed x64 test package opened no app socket, with the app started by `Invoke-CommandInDesktopPackage` under the account's package identity (`tests/ui/outbound-traffic-installed-standard-user.ps1`, run 51646838766). 2026-12-25: networking blocked before launch, with every launch made by a temporary standard account on the installed x64 test package, passes (`tests/ui/networking-blocked-installed-standard-user.ps1`, run 51668738996; the control runs inside the account's worker, and the worker's logon creates the profile, so the first launch is not a cold start). 2026-12-25: networking blocked before launch passes on the installed ARM64 test package, as the administrator and as a standard user (run 51792513185; PRODUCT.md "ARM64 installed networking blocked"). 2026-12-25: the outbound drives pass on the installed ARM64 test package, as the administrator and as a standard user, with no app socket (run 51820467471; `tests/ui/outbound-traffic.ps1` and `tests/ui/outbound-traffic-installed-standard-user.ps1`). Open: the signed package.
- [ ] Accessibility (release checklist item 4). 2026-12-20: keyboard-only drive of the core invoice task with real key presses passes 3 of 3 runs on the published x64 app (`tests/ui/keyboard-only.ps1`). It found and fixed two defects: focus jumped to Settings after reading a batch, and Enter in a form field did not confirm. Focus after launch, filing and undo fixed and asserted by the same drive (3 of 3 runs). 2026-12-21: focus after Preview, Move, Export and Save handoff fixed and asserted by the same drive on GitHub's Windows runner (window maximized). The extra Tab stops seen in the Save handoff dialog were a drive timing fault, now fixed in the drive; Save is the next stop in both CSV dialogs (4 of 4 runs). Open: Narrator speech order, high contrast, dark theme, 150% and 200% scale, the overflow menu in a narrow window. 2026-12-21: light, dark and high contrast checked from the real window image (`tests/ui/themes.ps1`, 3 of 3 runs on GitHub's runner at 96 dpi; a fixed-tint control build fails). Open: 150%/200% scale, Narrator, overflow menu. 2026-12-21: the confirm form opens at its title with all five values visible at 720 px (Confirm and Skip pinned below the scrolling fields), asserted by `themes.ps1`; the pre-fix build fails it. 2026-12-21: overflow menu in a narrow window (683 and 500 px) driven by keyboard (`tests/ui/narrow-window.ps1`); fixed focus jumping to Folder after Undo batches from the menu (focus now goes to the More button); the pre-fix build fails the drive. 2026-12-22: the de-DE confirm form at 720 px fits: the title, all five values and Confirm and Skip on one line, asserted by `long-labels.ps1` on GitHub's runner (run 50859139872). The pre-fix build cut off Skip and the Total box, and the drive now fails that build. The same build passes `themes.ps1`, `keyboard-only.ps1` and `narrow-window.ps1` (runs 50859770454, 50860265749, 50860943279). 2026-12-22: a long file name stays on one line in the confirm form's title, and Confirm and Skip fit at 720 px in seven languages (en-US, de-DE, el-GR, fr-FR, nl-NL, hi-IN, qps-ploc), asserted by `long-labels-locales.ps1` (run 50903279213; the pre-fix build fails it). 2026-12-22: at 683 px (a half-screen snap on a 1366 px laptop) the confirm form keeps at least 440 px, so Confirm and Skip fit in seven languages; `long-labels-locales.ps1` now runs 720 and 683 px (run 50947919254; the pre-fix build cut off el-GR's Skip at 683 px, run 50946809725). 2026-12-24: compact spacing below 660 px of client width or 700 px of client height, so the confirm form fits at 640 px wide and at 720 × 688 in seven languages, and regular spacing at 1024 × 788 (`tests/ui/layout-gates.ps1`, run 51558815669). 2026-12-25: all four Windows high contrast schemes apply and pass the same checks, each against its own theme file (`tests/ui/themes.ps1`, run 51701658932). 2026-12-27: the confirm form at 150% scale passes in seven languages at 720 × 670 DIPs on a 1920 × 1080 display, with the app reporting 144 dpi (`tests/ui/dpi-scale.ps1`, run 51983077534; PRODUCT.md "150% scale on the runner"). 200% cannot be measured on the runner: its largest mode, 1920 x 1080, allows 175% at most. Open: Narrator; 200% scale, which needs an owner check on a display that allows it; the themes at 150%. A window 640 px tall scrolls its fields; the owner accepted this on 2026-12-24 (not gated).
- [x] Batch states (release checklist item 4), 2026-12-22 and 2026-12-23: finished, partial, failed, error and running batch states captured from the real window by `tests/ui/batch-states.ps1` (runs 50980081827 and 51297422620; running on 2026-12-23). The results list stays at least 150 px wide beside the confirm form, measured 163 px at 683 px and 200 px at 720 px in seven languages (`tests/ui/long-labels.ps1`, run 50980628168).
- [ ] Observe five real bookkeepers, benchmark current monthly handoff against incumbent, and assess 30% time improvement and zero data loss before expanding automation.
- [ ] Right-to-left and CJK layout (release checklist item 5), 2026-12-26: the confirm form and main window in ar-SA, he-IL, ja-JP, ko-KR, zh-CN and zh-TW pass `tests/ui/layout-rtl-cjk.ps1` on CI, which the layout gates run (run 51954606643). The first run's right-to-left failures were left-to-right edge checks, fixed in `long-labels.ps1`. Open: a person's review of the translations and the launch locales.
- [ ] Store listing (release checklist item 6): en-US draft with a claim-by-claim evidence table, Partner Center privacy labels, screenshot plan and owner checklist, 2026-12-23 ([listing](../apps/file-organizer/store/listing/en-US.md)). Resubmitted 2026-12-24 (In certification). Open: the owner decisions in it, the release-candidate checks, screenshots from the release build and the support URL.


Invoice reconciliation follow-up: read-only bounded fingerprint/review snapshot, duplicate-vs-identity conflict flags and new-file CSV export implemented in source with tests. Verify CI and spreadsheet interoperability; page-level PDF text/OCR, manual review approvals and invoice-specific naming remain open.

## App icons and defects found while wiring them (2026-12-17)
- [x] 18 apps embed their icon, show it in the window, and have package logos in `store/assets/`. All 19 apps build and pass tests locally; each window was launched on x64. Quiet Theme has no art while on HOLD.
- [x] Published apps crashed at launch because the app's `.pri` and `.xbf` files were left out. Fixed 2026-12-18 with `EnableMsixTooling` in `Directory.Build.props`. `foundry.py publish` now requires the `.pri` and launches the app when the host can run it. All 19 win-x64 Native AOT builds passed that check locally.
- [x] Native AOT builds crashed or showed an error whenever an app filled a results list (seen in Port Doctor, Photo Rescue, Document Finder, File Organizer and Bug Report Capsule). Fixed 2026-12-18: `AllowUnsafeBlocks` lets CsWinRT generate the list support, and `CsWinRTAotWarningLevel=2` fails the build without it. Lists in those five apps were driven in win-x64 AOT builds with synthetic data. Lists built inside a library still need a copy in the app project.
- [ ] Drive the core task of every app in its native build; tests run in JIT and a launch check does not exercise the task.
- [ ] Build and launch-check win-arm64: not linked locally (no ARM64 C++ tools) and never launched on ARM64 hardware. 2026-12-25: the file-organizer and reference-counter test packages install, launch and uninstall on GitHub's `windows-11-arm` runner, a virtual machine, not a physical device. The file-organizer kill drives (batch and filing) and the networking drives (administrator and standard user) also pass on that runner (runs 51761658827, 51790488818 and 51792513185).
- [x] Apps were not DPI-aware and blurred above 100% scaling. Fixed 2026-12-18 with PerMonitorV2 in `shared/app.manifest`; path-lens now reports 144 DPI at 150% and loads 24 and 48 px icons. 100%, 200% and moving between monitors are not checked.
- [ ] At the default window size, fields are cut off or hidden in Marketplace Delivery Converter, API Regression Capsule, Photo Rescue, Document Change Evidence, Bilingual Dictation, Document Finder, Command Doctor, Bug Report Capsule and Project Recovery. Seen at 150%; the converter does the same without the DPI change. Set a suitable initial size or make the form scroll.
- [ ] Check icons in the real taskbar, Start menu and an installed package.

## Product P0 - Command Doctor (#15, path-lens)
- [x] Resolution prediction for new Command Prompt and Windows PowerShell 5.1 sessions; rules measured and re-verified with real shells (19/19 runs match).
- [x] Stale-window comparison from pasted where.exe / Get-Command -All output; explicit Unknown; system-vs-user scope explanation; one copy-only reordered user Path; never promotes an app execution alias.
- [ ] PowerShell 7 rules (measure on a machine that has it before offering it).
- [ ] Apply and undo the user PATH edit with exact REG_EXPAND_SZ value and type restore, plus a WM_SETTINGCHANGE broadcast; verify on Windows.
- [ ] Timed comparison with five developers vs PowerToys Environment Variables and Get-Command; stop paid scope if shell tools are equally fast.

Invoice Inbox OCR slice (2026-12-15): local PDF/scan reading (Windows.Data.Pdf + Windows.Media.Ocr, two-pass agreement) with page/row evidence, precision rules, and a same-invoice-other-file flag. Measured: OCR values are pre-filled for confirmation, never auto-accepted (an auto-proposal gate failed on the CI runner OCR build and a fresh held-out font); pre-fill accuracy 1,304/1,310 on this PC. Next: real anonymised supplier invoices, skewed phone scans, per-item approval, journaled invoice naming, then a timed comparison against File Juggler/File Arbor plus spreadsheet with five bookkeepers.
Marketplace Delivery Converter slice (2026-12-15): saved delivery contracts, Pad/Fit, minimum side, transparency background, independent on-disk JPEG verification and manifest. Measured on 200 synthetic images × 2 contracts: 0 non-compliant PASS outputs, 100% of feasible inputs converted. Next: XnConvert and Caesium timed comparison (needs owner approval to install), PNG/WebP output, real catalog images, Narrator pass, AOT publish.

## Product — Bug Report Capsule (#17)
- [x] Chosen-window capture that excludes covering windows (GDI occlusion test), minimized/closed refusal, blank-frame refusal.
- [x] Masks burnt into exported pixels; bundle verified after write; privacy-term block for text; 100-frame seeded leak benchmark (0 leaks).
- [ ] Ground-truth capture test for GPU-rendered windows (WinUI/DirectX); Windows 10, elevated and mixed-DPI behaviour.
- [ ] Recording (MP4/GIF) and trim; ticket templates.
- [ ] ScreenToGif + manual template baseline on the same 15 s defect; 10-user timing study; blinded reproduction ≥8/10.

## Product — Document Finder (#6)
- [x] Scanned PDF/TIFF/image ID search with page boxes, exact and OCR-tolerant tiers, citation CSV with hashes, per-page coverage, cloud-only skip, OCR cache keyed by content hash.
- [x] Synthetic benchmark with held-out seed (97/100 recall@10, 0 near-miss hits).
- [ ] Kensaku/Dowse/Everything on the same corpus; 500 real scanned PDFs with 100 labelled tasks; median retrieval time.
- [ ] Phrase (non-ID) search over OCR text; version grouping; background/incremental OCR queue; visual check of the highlight.

## Product — Photo Rescue (#8)
- [x] Recursive read-only import review with exact (byte-verified), edited-copy, burst, RAW-partner and unknown classes; uncertain items copied by default.
- [x] Verified non-overwriting copy plan with manifest; synthetic labelled benchmark (2 seeds) and UIA drive.
- [ ] Real phone export corpus (HEIC, Live Photos, video), 500 labelled pairs, KeepOne/Czkawka review-time comparison (needs owner approval to install).
- [ ] Persistent archive index for large libraries; quarantine/restore of user-approved duplicates; AOT, installer, signing.

## Product — Table Cleaner (OFL-08, prototype)
- [x] Scaffolded from the generator on 2026-12-24 as an unvalidated prototype (owner decision). `foundry check` passes on x64 with the starter's tests only (8 of 8). Brief: [products/briefs/21-table-cleaner.md](products/briefs/21-table-cleaner.md).
- [ ] Owner decisions: product name, permission to install DuckDB and a spreadsheet tool (both downloads), price.
- [ ] Benchmark plan in the brief (fixture, incumbents, scoring, thresholds), then the run. Stop if the gate fails.
- [ ] Only after a pass: the core job with regression tests on synthetic fixtures; Codex art (missing, because Codex was unavailable on 2026-12-24); accessibility, localization, telemetry review and Store work.

## Product — Document Change Evidence (rank 2, `local-ai-workbench`)

- [x] Upload claim: the silent build opened no socket during a comparison (run 51903036029), and the release candidate sent only allowlisted batches to a test endpoint with no document text in any batch (run 51903294741), 2026-12-26 ([PRODUCT.md](../apps/local-ai-workbench/PRODUCT.md#outbound-traffic-and-the-never-uploaded-claim-2026-12-26)). Not verified: ARM64, the installed package, a standard user, the Store-signed package, real documents.
- [ ] Owner decisions: the privacy declaration for the random install identifier in each usage batch, and whether the test-endpoint release-candidate check counts as the gate for the upload wording.

## Microsoft Store release path

- [x] Inventory 19 executable projects: 18 prototype products and one internal canary. Eighteen apps have package logo files under `store/assets`; `theme-schedule` remains HOLD without Store art. No app has a Partner Center identity or app-specific Store manifest, and no product manifest selects MSIX yet.
- [x] Record the owner's Company Partner Center account choice and prepare the current enrollment and verification checklist in `docs/STORE_ACCOUNT_SETUP.md`.
- [x] Owner has the Company Partner Center account; it can submit apps (owner, 2026-12-23). The tracker records vetting as Pending on 2026-12-23.
- [ ] Owner confirms Partner Center vetting is complete and Apps & Games access works.
- [x] Implement the fail-closed MSIX adapter (`foundry.py msix`, test/store flavors). Store flavor requires app status `beta`/`ready`, explicit `msix` packaging, Partner Center identity values and app artwork; test identity and assets cannot be uploaded.
- [x] PR #16 head `84f2218`: CI run 50116897452 built test-flavor Native AOT MSIX packages for win-x64 and win-arm64 after merging current main. Build evidence only; the AOT packages were not installed or launched.
- [x] PR #16 head `84f2218`: Foundry CI run 50116897458 passed all 21 jobs, including validation/tool checks and all 19 app build/test shards.
- [ ] Repeat the x64 JIT install/launch/update/uninstall smoke test against the current mainline; its previous pass predates the app-icon and WinUI publish-resource changes.
- [ ] Install-test the current AOT package on Windows x64 and ARM64; verify app workflows, Store-managed updates, offline use, local-data handling and migration where applicable.
- [ ] Finish `file-organizer` product, design, accessibility, privacy, security and comparative gates before reserving its name or setting a Store identity. It remains a prototype.
- [ ] Complete listing copy, localized metadata, screenshots from the shipping build, markets and age rating for each qualified product; submit one app at a time and record certification plus listing URL.

Do not mark a prototype as published or silently omit it from the portfolio tracker. `theme-schedule` is commercial HOLD and `reference-counter` is internal until their documented status gates change.
## Product P1 - Bilingual Dictation glossary
- [x] Session glossary: automatic only for exact multi-word spoken forms, suggestions for single words and sound-alikes, corrections learned and automatic after two confirmations; benchmark on Windows recogniser output with a held-out voice.
- [ ] Whisper and Vietnamese/code-switch corpus (consented or synthetic speakers); the held-out English result misses the 20% error gate (6%).
- [ ] Compare with Handy/OpenWispr using the same glossary (needs owner approval to install); measure correction time with users.
- [x] Saved glossaries (plain .txt, learned corrections kept, never overwrites other files).
- [ ] Microphone with consent, target-safe insertion with focus-change tests.
