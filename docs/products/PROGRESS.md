# Product progress

2026-12-12: imported all 20 ideas; consolidated two overlaps, leaving 18 product directions. First wave source prototypes authored for File Organizer, Path Lens, Port Lens. Each has a separate solution, core, unit test project, manifest and product brief. No Windows build or user validation claimed. No production releases.

Next: qualify foundation PR, verify CLI graph and Windows build/test for the three prototypes, verify actual Windows behavior, then fix defects and collect user feedback. File Organizer needs undo/history and junction/permission tests before real-data release. Path Lens needs actual reversible user PATH editing if validated. Port Lens needs test against real netstat output and localization. Keep all three prototype status until evidence supports promotion.

Do not add production paywalls, marketing claims, install bundles or more apps until the canary and this batch provide trustworthy feedback.

2026-12-12 competitive research: foundation PR #1 merged; first-wave PR #2 remains open and its original CI run 48969832926 failed. Added all 20 competitive specs, updated catalog priorities and three app briefs. No feature implementation or benchmark execution in this research change. Next fix CI, measure competitor baselines, implement and test the three P0 wedges. See COMPETITIVE_STRATEGY.md.


2026-12-12 V2: PR #1, #2 and #5 are now merged (verified GitHub). Added 20 specific research briefs and updated catalog and prototype product targets. Historical failed CI entry is not the current merge status; do not infer Windows/AOT qualification from merge alone. No source implementation, actual incumbent benchmarks, customer interviews or releases performed in this V2 change.


2026-12-12: fixed PR #7 graph test fixture isolation (it incorrectly included the growing product catalog). Authored six new bounded functional slices: #6 exact text evidence search, #8 read-only photo import hash audit, #14 deterministic text version comparison, #16 JSON contract comparison, #17 structured report composer, #18 JPEG constraint conversion. Added independent WinUI projects, pure .NET core tests, solutions, manifest and per-app limitations. No actual AOT, installed competitor comparison, UI testing or production qualification claimed. Total product prototypes after merge: 9 distinct; 1 internal reference app. #9 and #13 remain feature tracks. Next prioritize Windows compile/test failures, P0 Invoice Inbox/Command Doctor/Port Doctor depth, and remaining distinct product workflows. Do not promote stub or partial slice to release-ready.


2026-12-12: expanded all three P0 prototypes with bounded evidence-first workflows: invoice text review, bare-command candidates, endpoint diagnosis. Added regression test source; no claims of full V2 or actual test success. Existing move workflow is still not crash-recoverable. No release.


2026-12-12: added six bounded desktop/productivity prototypes (#1+#9 explicit project checkpoint and next-action recovery; #2 sampled local status window; #3 verified shortcut copy; #4 read-only legacy Explorer registry inventory; #7 manual expiring snippets; #11 voluntary monotonic focus session). Fifteen distinct product prototypes plus reference canary after merge. Three distinct product directions remain without application source: #10 offline dictation, #12 reliable macro recording/replay, #19 theme guard (HOLD). No automatic session capture, shell injection, app blocking, background clipboard monitoring or production release; actual Windows/AOT/UX and comparative evidence remains pending.


2026-12-12: implemented bounded slices for final three distinct directions: #10 explicit local WAV transcription via user-trusted whisper.cpp CLI/model; #12 manual checklist with foreground identity verification (no automatic macro execution); #19 read-only presentation theme observation (commercial HOLD). All 18 distinct products now have source projects and core test source; 20 original ideas remain tracked. #9 next-action checkpoint is partially implemented, #13 advanced portable profiles are not yet implemented. No public release, installed-system test, model qualification or full competitive benchmark claimed.


2026-12-12: #13 portable read-only Explorer profiles and comparisons authored, so both feature tracks now have a bounded source slice. Added portfolio audit in the existing Python test suite: validates stable IDs, 18 unique product manifests, matching status, independent solutions, tests and hold constraints. This makes a full portfolio affected run mandatory for the new tooling. No release or actual comparison/UX evidence claimed.
2026-12-12 File Organizer P0: replaced the direct generic move path with local write-ahead intent journaling and hash-checked latest-batch recovery. Added explicit WinUI recovery workflow and regression test source. Invoice review remains text-only; journal not yet integrated with invoice-specific naming/export. No actual Windows, process-kill, power-loss, AOT or competitor benchmark evidence in this source change. Remain prototype; next verify CI and installed recovery, then finish invoice reconciliation before adding broad features.


2026-12-12 File Organizer follow-up: implemented a bounded read-only invoice reconciliation snapshot, separate repeated-byte and conflicting-identity flags, all-file review rows, explicit non-overwriting CSV export and regression test source. Stacked on recovery PR #13 to preserve its review boundary. PDF/image content extraction, OCR, approvals and invoice-specific moves remain pending. No production release, comparative benchmark or real customer evidence.

2026-12-16 Marketplace Delivery Converter: measured its delivery gate through the real UI on 2x200 synthetic files with an independent GDI+ verifier. Found that truncated JPEGs were delivered as PASS (Windows imaging fills missing rows): now rejected. Now 0 non-compliant PASS outputs, 240/240 feasible converted, EXIF upright 60/60, originals unchanged; size-limit failures say what would fit. XnConvert/Caesium not compared. foundry check: 6 tests.

2026-12-16 Marketplace Delivery Converter vs Caesium CLT 1.5.0 (412 synthetic files, independent GDI+ verifier): 0 wrong deliveries vs 135 (sideways EXIF photos, truncated JPEGs delivered, PNG written as .jpg), 252/252 vs 187 correct on photos/rotated/large, ~3x faster. Added scaled decoding for 30-120 MP photos and a flagged low-quality step down to 0.25. Caesium still wins on bytes per quality (noise images 30/30 vs 4/30); accepted, no new encoder package. XnConvert not compared.

2026-12-16 Marketplace Delivery Converter vs NConvert 7.315 (XnConvert's engine; XnConvert itself has no CLI): NConvert matches it on every deliverable image (120/120, PNGs, large, rotated) and its q85 preset is ~25% faster, but delivered all 15 truncated JPEGs per set and turned transparent backgrounds black. App now delivers opaque PNG contents as real JPEG and skips transparent PNGs with a reason. 0 wrong deliveries.

2026-12-16 Delivery Converter vs XnConvert 1.118 GUI (computer use, seed-7, 200 files, fit 1600 reduce-only, q85): 120/120 deliverable images correct, but 45 broken deliveries (15 truncated photos written as damaged JPEGs with no warning, 30 over 300 KB; no size-target option). This app: 0 broken, 120/120.
