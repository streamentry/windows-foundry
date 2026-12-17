# Portfolio completion tracker

The 20 original ideas represent 18 distinct products plus two feature tracks. Do not confuse a prototype with a complete release. Evidence must include build, real Windows UX, AOT architectures, installer/signing, accessibility, safety and comparative task test before release.

| Idea | Product | Current source slice | Remaining before V2 candidate |
| --- | --- | --- | --- |
| 1 | Project Recovery | Explicit checkpoint prototype | Explicit recovery/verification adapters, layout, checkpoint, failure reporting |
| 2 | QuietBar Travel | Event-driven status window (minute clock, power/network events, sampling only while visible, static bars); own CPU cost 112 ms/min visible and 25 minimized vs 1,547/1,166 for the previous build ; vs TrafficMonitor 1.86 Lite: CPU 58-66 % lower visible, 95-99 % minimized, memory 3-4.5x higher (AOT 109 vs 37 MB) (2026-12-17); experimental Win32 window: 21 MB working set / 5 MB private vs TrafficMonitor 36-38 / 10 MB (2026-12-18); AOT publish output crashes: app .pri/.xbf missing | Owner decision on the Win32 window, Narrator/dark/high-contrast check of it, YASB comparison (MSI, needs admin), 8 h battery/AC traces, mic state, appbar, per-monitor layout, user setup timing |
| 3 | Desktop Reset | Shortcut backup/restore prototype | Supported shortcut inventory/migration, restore and failure evidence |
| 4 | Explorer Doctor | Legacy registration inventory prototype | Supported shell inventory, timing and reversible edits |
| 5 | Invoice Inbox | Prototype | Evidence-backed invoice extraction, reconciliation, durable journal, crash/undo |
| 6 | Document Finder | Prototype | PDF/OCR page evidence, coverage, indexing and benchmarks |
| 7 | Private ClipBox | Manual expiring snippets prototype | Explicit capture and exclusion enforcement, bounded encrypted storage |
| 8 | Photo Rescue | Prototype | Byte verification, derivative metadata, recursive import and quarantine/restore |
| 9 | Project Handoff | Track #1 | Next-action notes, safe switching |
| 10 | Bilingual Dictation | User-provided local engine, WAV transcription prototype | Local model, microphone, insertion guard, bilingual benchmark |
| 11 | Intentional Focus | Voluntary timer prototype | Voluntary session/intent checkpoint, emergency override |
| 12 | Reliable Checklist Macro | Manual checklist and target verification prototype | Explicit recording and supported selectors, fail-stop, emergency stop |
| 13 | Explorer Support Profiles | Track #4: portable read-only profile comparison | Supported reversible edits and rollback |
| 14 | Document Change Evidence | Prototype | PDF/table extraction and evidence version pairing |
| 15 | Command Doctor | Prototype | Shell-specific command evidence, safe proposed diff and recovery |
| 16 | API Regression Capsule | Prototype | Sanitized fixture import/export, deterministic replay, regression |
| 17 | Bug Report Capsule | Prototype | Real capture/redaction verification, ZIP, independent reproduction |
| 18 | Marketplace Delivery Converter | Prototype | Actual JPEG fixture results, exact dimensions/alpha/metadata, manifest |
| 19 | Quiet Theme | Read-only observation prototype; commercial HOLD | Validate unresolved presenter demand; no generic scheduler |
| 20 | Port Doctor | Prototype | Bind/connect decision tree and verified unknowns |

Current tranche: source only, not production. Update each row only with links to actual evidence; no percentages guessed. Product-specific gates remain in V2 briefs.


All 18 distinct directions now have application source (plus one internal reference canary). #9 and #13 are feature tracks, not duplicate executables. This does not mean 20 complete apps or production readiness. #13 portable read-only profiles are implemented; edits/rollback remain pending. #19 stays commercial HOLD. No release or superiority claim.
