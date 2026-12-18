# Portfolio completion tracker

The 20 original ideas represent 18 distinct products plus two feature tracks. Do not confuse a prototype with a complete release. Evidence must include build, real Windows UX, AOT architectures, installer/signing, accessibility, safety and comparative task test before release.

| Idea | Product | Current source slice | Remaining before V2 candidate |
| --- | --- | --- | --- |
| 1 | Project Recovery | Explicit checkpoint prototype | Explicit recovery/verification adapters, layout, checkpoint, failure reporting |
| 2 | QuietBar Travel | Event-driven status window (minute clock, power/network events, sampling only while visible, static bars); own CPU cost 112 ms/min visible and 25 minimized vs 1,547/1,166 for the previous build ; vs TrafficMonitor 1.86 Lite: CPU 58-66 % lower visible, 95-99 % minimized, memory 3-4.5x higher (AOT 109 vs 37 MB) (2026-12-17); experimental Win32 window: 21 MB working set / 5 MB private vs TrafficMonitor 36-38 / 10 MB (2026-12-18); AOT publish output crashes: app .pri/.xbf missing | Owner decision on the Win32 window, Narrator/dark/high-contrast check of it, YASB comparison (MSI, needs admin), 8 h battery/AC traces, mic state, appbar, per-monitor layout, user setup timing |
| 3 | Desktop Reset | Shortcut backup/restore prototype | Supported shortcut inventory/migration, restore and failure evidence |
| 4 | Explorer Doctor | Legacy registration inventory prototype | Supported shell inventory, timing and reversible edits |
| 5 | Invoice Inbox | Prototype: local PDF/scan OCR pre-fill (never auto-accepted), 1,304/1,310 pre-filled values correct on synthetic PDFs ([PRODUCT](../../apps/file-organizer/PRODUCT.md)) ; confirm-and-file handoff: one-key confirm of pre-filled values, journaled undoable renaming into Filed\YYYY-MM, handoff CSV of every file; supplier memory from confirmed sender details: 209/240 correct supplier pre-fills, 0 wrong, 90% fewer supplier characters typed (synthetic, 2026-12-18), confirmed across two launches in the real window; rotated scans (90/180/270 degrees) read like upright ones, 26/26 (synthetic) | Real invoices and phone scans, installed crash/undo tests, File Juggler comparison (download needs owner approval), bookkeeper timing |
| 6 | Document Finder | Prototype: scanned PDF/TIFF ID search with page boxes, coverage, citations, OCR cache; synthetic recall@10 97/100 held-out, 0 near-miss hits | Kensaku/Dowse/Everything comparison, real 500-PDF corpus, timing benchmark, phrase search, AOT/installer |
| 7 | Private ClipBox | Manual expiring snippets prototype | Explicit capture and exclusion enforcement, bounded encrypted storage |
| 8 | Photo Rescue | Prototype: recursive import review (exact byte-verified, edits, bursts, RAW partners), verified non-overwriting copy plan with manifest, synthetic labelled benchmark passed | Real phone/HEIC corpus, KeepOne/Czkawka comparison, 500-pair corpus, persistent index, quarantine/restore, AOT/installer |
| 9 | Project Handoff | Track #1 | Next-action notes, safe switching |
| 10 | Bilingual Dictation | User-provided local engine, WAV transcription prototype; session glossary with safe auto-fix, suggestions and learned corrections. On held-out whisper Small output (synthetic TTS, 2 voices): 25-30% fewer term errors than a conservative bound of the better path of a port of Handy 0.10.3's custom-word rule, 0-1 retyped terms vs 10-12, 0 wrong auto-fixes; fixed Vietnamese prompt corruption (2026-12-17) | Handy end to end (no microphone on this PC), real speakers, Vietnamese, timing, microphone and insertion guard |
| 11 | Intentional Focus | Voluntary timer prototype | Voluntary session/intent checkpoint, emergency override |
| 12 | Reliable Checklist Macro | Manual checklist and target verification prototype | Explicit recording and supported selectors, fail-stop, emergency stop |
| 13 | Explorer Support Profiles | Track #4: portable read-only profile comparison | Supported reversible edits and rollback |
| 14 | Document Change Evidence | Prototype | PDF/table extraction and evidence version pairing |
| 15 | Command Doctor | Prototype: cmd/PowerShell 5.1 resolution verified against real shells (19/19), seeded 32/32, UIA-driven ([PRODUCT](../../apps/path-lens/PRODUCT.md)) | PowerShell 7, apply/undo of user PATH edit with exact value/type restore, user comparison vs PowerToys/Get-Command |
| 16 | API Regression Capsule | Prototype | Sanitized fixture import/export, deterministic replay, regression |
| 18 | Marketplace Delivery Converter | Prototype: contract, Pad/Fit, alpha, metadata strip, on-disk verification, manifest; 0 non-compliant PASS outputs over 400 synthetic conversions ([PRODUCT](../../apps/batch-converter/PRODUCT.md)) | XnConvert/Caesium timed comparison, real catalog images, PNG/WebP output, Narrator, AOT/installer |
| 17 | Bug Report Capsule | Prototype: chosen-window capture (occlusion test passes for GDI), masks, verified ZIP (0/100k seeded pixels leaked) | GPU-window ground truth, recording/trim, ScreenToGif benchmark, QA user study, independent reproduction |
| 19 | Quiet Theme | Read-only observation prototype; commercial HOLD | Validate unresolved presenter demand; no generic scheduler |
| 20 | Port Doctor | Bind/connect verdicts with excluded ranges; 30/30 seeded fixture; real-socket ground truth on Windows 11 x64 (apps/port-lens/PRODUCT.md) | Timed comparison vs TCPView+netstat/netsh with real developers, WSL/container forwarding, Narrator/DPI/ARM64, installer |

Current tranche: source only, not production. Update each row only with links to actual evidence; no percentages guessed. Product-specific gates remain in V2 briefs.


All 18 distinct directions now have application source (plus one internal reference canary). #9 and #13 are feature tracks, not duplicate executables. This does not mean 20 complete apps or production readiness. #13 portable read-only profiles are implemented; edits/rollback remain pending. #19 stays commercial HOLD. No release or superiority claim.
