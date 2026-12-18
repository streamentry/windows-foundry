# Competitive product strategy — 2026-12-12

## Evidence and limits
Desk research of official product pages, documentation, repositories and community search. No competitor installations, feature-by-feature verified absence, current market share, conversion, revenue or performance measurements. Source URLs below are primary reference entry points, not proof that a competitor lacks a feature. Verify installed versions and current terms during benchmark. All proposed advantages and thresholds are hypotheses. Never market unmeasured superiority.

## Portfolio thesis
Free incumbents are the baseline. Win a complete task through fewer steps, trustworthy recovery, actionable diagnosis or verifiable output. Native UI/local-first is a constraint, not a moat. Preserve the original 20 ideas; #9 and #13 are feature tracks of #1 and #4. Priority is a qualitative decision based on pain, testability, distribution intent and cost, not a measured market ranking. P0 means improve existing prototypes; P1 means test demand next; P2/P3 means defer until evidence; HOLD means no commercial build without differentiated demand.

## New idea intake

The shared [idea registry](../../ideas/README.md) records incoming concepts and maps overlaps to the existing 20 stable specifications. Its source IDs are separate from those product IDs. Entries are unvalidated hypotheses and do not change priority or authorize a build.

## Product specs
### 1. Project Resume — P1
- Baseline: PowerToys Workspaces; DisplayFusion
- Sources: <https://learn.microsoft.com/en-us/windows/powertoys/workspaces> · <https://www.displayfusion.com/Features/>
- Job: Recover a project after reboot or monitor change, not just launch windows.
- Differentiation hypothesis: Preview missing resources; restore supported folders, apps and browser sessions via explicit adapters; monitor-relative layout; per-item retry and honest partial results.
- Free: One workspace with full recovery report
- Pro hypothesis: Multiple projects, reusable adapters and versioned checkpoints
- Candidate acceptance test: 12 supported resources, reboot plus monitor unplug: >=11 restored within 60s; every failed item explained; no duplicate launches.

### 2. QuietBar — P3
- Baseline: YASB; Zebar
- Sources: <https://github.com/amnweb/yasb> · <https://github.com/glzr-io/zebar>
- Job: A useful status bar in 30 seconds without YAML or a scripting runtime.
- Differentiation hypothesis: Native visual editor; battery-aware sampling; per-monitor fullscreen suppression; keyboard accessible widgets; import/export declarative config.
- Free: Clock, battery, CPU, RAM and visual layout
- Pro hypothesis: Additional workflow widgets and per-monitor profiles
- Candidate acceptance test: 5 novices configure 4 widgets in <=60s median; idle CPU <0.5% on defined reference PC; no fullscreen overlap.

### 3. Desktop Reset — P3
- Baseline: Stardock Fences
- Sources: <https://www.stardock.com/products/fences/>
- Job: Recover a familiar desktop layout after dock/undock and organize without moving files.
- Differentiation hypothesis: Preview logical groups and monitor-specific snapshots; recovery report; reversible layout operations; supported shell boundaries; no Explorer injection.
- Free: Manual groups and layout recovery
- Pro hypothesis: Contextual profiles and rules
- Candidate acceptance test: Restore >=95% of 100 icons over 20 supported display changes; zero changed file paths; unsupported operations clearly reported.

### 4. Shell Lens — P3
- Baseline: Nilesoft Shell; ShellMenuView; ShellExView
- Sources: <https://nilesoft.org/> · <https://www.nirsoft.net/utils/shell_menu_view.html> · <https://www.nirsoft.net/utils/shexview.html>
- Job: Diagnose which installed app owns an Explorer menu entry and safely undo supported changes.
- Differentiation hypothesis: Separate legacy verbs, handlers and modern packaged extensions; show provenance, scope and support status; dry-run registry diff and backup; no unsupported modern menu claims.
- Free: Inventory, safe supported edits and restore
- Pro hypothesis: Fleet/profile export and repeatable diagnostics
- Candidate acceptance test: All 20 supported seeded entries attributed correctly; 20 edit/restore cycles recover exact values/types; unsupported entries never modified.

### 5. File Organizer — P0
- Baseline: File Juggler; DropIt; File Arbor
- Sources: <https://www.filejuggler.com/> · <https://www.dropitproject.com/> · <https://filearbor.com/>
- Job: Turn a messy recurring document inbox into a predictable workflow without fear of losing files.
- Differentiation hypothesis: Visual rules with sample matching; staged dry run with reasons and collisions; crash-recoverable write-ahead journal; reversible move; wait for stable downloads; optional local PDF text rules; explain every action.
- Free: Manual preview, rules, safe moves, undo and history
- Pro hypothesis: Watched folders, advanced conditions, reusable document workflows
- Candidate acceptance test: 1000-file synthetic corpus with conflicts, junctions and crash injection: zero lost/overwritten files; 100% recoverable committed moves in supported cases; median rule setup <=3 min.

### 6. Evidence Search — P1
- Baseline: Everything; Agent Ransack; Recoll
- Sources: <https://www.voidtools.com/> · <https://www.mythicsoft.com/agentransack/> · <https://www.recoll.org/>
- Job: Find the exact page or paragraph inside private scanned documents.
- Differentiation hypothesis: User-selected roots; incremental lexical index and OCR; page preview and highlighted matches; index freshness and failed-file reporting; optional local semantic rerank only after lexical baseline.
- Free: Filename/text/OCR search for selected folder
- Pro hypothesis: Saved collections, advanced OCR workflows and indexing profiles
- Candidate acceptance test: On labeled 1000-document mixed corpus, recall@10 >=90% for supported queries and p95 warm query <300ms; every OCR hit links to correct page; no outside-root indexing.

### 7. Private ClipBox — P1
- Baseline: Ditto; CopyQ; Windows clipboard history
- Sources: <https://ditto-cp.sourceforge.io/> · <https://copyq.readthedocs.io/en/latest/> · <https://support.microsoft.com/windows>
- Job: Retrieve work snippets without building an accidental password archive.
- Differentiation hypothesis: Opt-in capture; honor clipboard exclusion formats; exclude selected apps and private sessions; bounded retention; encrypted local storage; format-aware search; instant plain-text paste; no claims of perfect secret detection.
- Free: Search, pins, exclusions, delete all and retention
- Pro hypothesis: Snippet templates and project collections
- Candidate acceptance test: 100 seeded permitted items retrievable; zero persistence for supported exclusion signals and excluded apps across test matrix; popup p95 <150ms warm.

### 8. Photo Rescue — P1
- Baseline: Czkawka; dupeGuru; Duplicate Cleaner
- Sources: <https://github.com/qarmin/czkawka> · <https://dupeguru.voltaicideas.net/> · <https://www.digitalvolcano.co.uk/duplicatecleaner.html>
- Job: Review family photo duplicates without accidentally discarding originals or memories.
- Differentiation hypothesis: Separate exact hash and near matches; compare metadata, resolution, edits, burst groups; explain keep suggestion; quarantine with manifest and restore; never auto-delete near matches.
- Free: Exact and near-match review, quarantine and restore
- Pro hypothesis: Large library sessions and advanced grouping rules
- Candidate acceptance test: Labeled 500-pair corpus: >=95% precision at default near-match threshold; zero automatic deletions; restore 100% of supported quarantined files.

### 9. Project Switch (feature of #1) — P1
- Baseline: PowerToys Workspaces; browser tab groups
- Sources: <https://learn.microsoft.com/en-us/windows/powertoys/workspaces> · <https://support.google.com/chrome/>
- Job: Switch projects without losing the next action or reopening unrelated work.
- Differentiation hypothesis: Named workspace state, explicit next-action note, supported browser profile/tab groups via opt-in adapter, preview before closing anything; never close unsaved apps automatically.
- Free: Two named workspaces and safe switch
- Pro hypothesis: Reusable checkpoints and project-specific rules
- Candidate acceptance test: Switch between 3 projects 10 times with zero lost unsaved documents or duplicate launches; median <=15s to resume supported resources.

### 10. Private Dictation — P1
- Baseline: Handy; Wispr Flow; Windows voice typing
- Sources: <https://github.com/cjpais/Handy> · <https://www.wisprflow.ai/> · <https://support.microsoft.com/windows>
- Job: Accurate private dictation into work apps, particularly mixed Vietnamese/English technical speech.
- Differentiation hypothesis: Push-to-talk, visible mic indicator, local model choice by hardware, custom glossary, preview correction, safe insertion with fallback copy; optional local punctuation; no silent cloud fallback.
- Free: Offline dictation, correction and safe insertion
- Pro hypothesis: Domain glossaries, model profiles and custom formatting workflows
- Candidate acceptance test: On consented EN/VI/code-switch benchmark, WER at least 15% relatively lower than selected local baseline or demonstrate materially faster correction; p95 final latency <=2s after 10s utterance on stated hardware.

### 11. Intentional Focus — P2
- Baseline: Cold Turkey; Freedom
- Sources: <https://getcoldturkey.com/features/> · <https://freedom.to/>
- Job: Interrupt habitual app switching without coercive lockouts or brittle system changes.
- Differentiation hypothesis: User-chosen intention, short delay before excluded apps, local schedule, transparent override and emergency access; distinguish self-report from observed behavior.
- Free: Focus timer, interruption prompt, override
- Pro hypothesis: Recurring schedules and personal patterns
- Candidate acceptance test: 7-day crossover with 10 volunteers: >=20% fewer self-designated unwanted switches than timer-only control; emergency override succeeds in every test.

### 12. Reliable Macro — P3
- Baseline: AutoHotkey; Pulover; Jitbit
- Sources: <https://www.autohotkey.com/> · <https://www.macrocreator.com/> · <https://www.jitbit.com/macro-recorder/>
- Job: Repeat a desktop workflow robustly after layout changes instead of replaying coordinates blindly.
- Differentiation hypothesis: Explicit recording indicator; UI Automation selectors and bounded waits; dry run, step editor, fail-stop on mismatch, emergency stop; redact sensitive fields, no background keylogging.
- Free: Record, edit and replay one workflow safely
- Pro hypothesis: Reusable subflows and advanced conditions
- Candidate acceptance test: 20 supported workflows across DPI/window moves: >=95% successful replay; zero actions against wrong target in negative tests; stop within 1s.

### 13. Shell Lens Advanced (feature of #4) — P3
- Baseline: Nilesoft Shell; ShellExView
- Sources: <https://nilesoft.org/> · <https://www.nirsoft.net/utils/shexview.html>
- Job: Make a repeatable, reviewable cleanup profile for supported shell entries.
- Differentiation hypothesis: Export portable intent not machine-specific raw paths; compare/apply supported changes individually; rollback exact registry value/type; signed or reviewed recipe provenance.
- Free: Profile preview and rollback
- Pro hypothesis: Multiple machine profiles and policy reports
- Candidate acceptance test: Import profile on 3 distinct test VMs: no unsupported entry modified; every mismatch reported; rollback restores baseline.

### 14. Private Document Desk — P2
- Baseline: LM Studio; Open WebUI; Jan
- Sources: <https://lmstudio.ai/> · <https://docs.openwebui.com/> · <https://jan.ai/>
- Job: Answer a question about private documents with verifiable page-level evidence, not another generic chat GUI.
- Differentiation hypothesis: Local retrieval, page-level citations, source highlighting, unsupported-answer abstention, document versioning and model resource budget; treat document text as untrusted.
- Free: One collection, local questions and citations
- Pro hypothesis: Reusable research collections, batch evidence exports
- Candidate acceptance test: 100 labeled questions with unanswerable and injection cases: >=90% citation precision, >=90% abstention on unanswerable set; no unintended network or tool execution.

### 15. PATH Doctor — P0
- Baseline: PowerToys Environment Variables; Rapid Environment Editor
- Sources: <https://learn.microsoft.com/en-us/windows/powertoys/environment-variables> · <https://www.rapidee.com/en/about>
- Job: Explain why the wrong python, node or executable runs in a specific shell.
- Differentiation hypothesis: Simulate effective PATH order by shell and scope, show competing executables and unresolved variables, compare actual shell resolution, preview reversible user-only fixes; preserve raw types and order.
- Free: Diagnosis, conflict explanation, backup, safe edit and undo
- Pro hypothesis: Per-project environment profiles and reproducible snapshots
- Candidate acceptance test: 20 seeded resolution cases across supported shells: >=95% correct predicted first match; no secret env values logged; exact user registry value/type restoration after edit.

### 16. API Fixture Studio — P2
- Baseline: HTTP Toolkit; Mockoon
- Sources: <https://httptoolkit.com/> · <https://mockoon.com/>
- Job: Turn an explicitly captured development API example into a reproducible offline test fixture.
- Differentiation hypothesis: Loopback-only by default; redact credentials; deterministic responses, latency/error scenarios, export versionable fixtures and contract tests; TLS interception excluded from first release.
- Free: Local mock, explicit capture/import, fixture export
- Pro hypothesis: Scenario packs and contract regression comparisons
- Candidate acceptance test: Replay 100 fixture requests with deterministic output; zero credentials in exported synthetic secret cases; loopback-only binding verified.

### 17. Private Bug Clip — P2
- Baseline: ShareX; ScreenToGif; Snipping Tool
- Sources: <https://getsharex.com/> · <https://www.screentogif.com/> · <https://support.microsoft.com/windows>
- Job: Create a share-ready bug report clip without accidentally leaking notifications or private windows.
- Differentiation hypothesis: Explicit window/region selection; visible recording state; local crop, redaction and annotation before export; optional keyboard/click overlay without recording text; size estimate.
- Free: Capture, trim, redact and local export
- Pro hypothesis: Reusable bug-report presets and batch exports
- Candidate acceptance test: 10 users create redacted 15s bug clip in median <=45s; frame-by-frame synthetic redaction verification; no upload by default.

### 18. Delivery Converter — P1
- Baseline: XnConvert; PowerToys Image Resizer
- Sources: <https://www.xnview.com/en/xnconvert/> · <https://learn.microsoft.com/en-us/windows/powertoys/image-resizer>
- Job: Produce a folder of images that meets a marketplace/client size and dimension contract on first try.
- Differentiation hypothesis: Target bytes and dimensions with quality floor; preview metadata removal and color handling; deterministic names; preserve originals; per-file failure report and reusable delivery manifest.
- Free: Local batch resize/convert, target constraints, report
- Pro hypothesis: Saved delivery profiles and advanced batch pipelines
- Candidate acceptance test: 200 supported images: >=95% meet feasible constraints, 100% infeasible cases reported, originals byte-identical; compare task time against incumbent.

### 19. Quiet Theme — HOLD
- Baseline: Auto Dark Mode; PowerToys Light Switch
- Sources: <https://github.com/AutoDarkMode/Windows-Auto-Night-Mode> · <https://learn.microsoft.com/en-us/windows/powertoys/>
- Job: Avoid disruptive theme changes during presentations and focus sessions.
- Differentiation hypothesis: Time-based schedule, explicit override, respect fullscreen and accessibility, resume after session, log reason, local sunrise calculation with user-entered location.
- Free: Schedule, overrides and presentation suppression
- Pro hypothesis: Optional multi-context profiles only if demand proven
- Candidate acceptance test: 30 simulated transitions across DST/sleep/fullscreen: no theme change during protected session; correct recovery after session; no location upload.

### 20. Port Doctor — P0
- Baseline: Sysinternals TCPView; netstat; Resource Monitor
- Sources: <https://learn.microsoft.com/en-us/sysinternals/downloads/tcpview> · <https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/netstat>
- Job: Explain why localhost:PORT cannot bind or connect, not just list sockets.
- Differentiation hypothesis: On-demand diagnostic decision tree: bound listener, process identity, IPv4/IPv6 mismatch, excluded ranges where available, privilege/visibility uncertainty; copy redacted evidence and next safe steps; no automatic process kill.
- Free: Port diagnosis, endpoint snapshot and safe report
- Pro hypothesis: Project watchlists and bounded history/diff
- Candidate acceptance test: 20 seeded bind/connect failure cases: >=90% correct cause or explicit unknown, zero destructive remediation; median diagnosis <=30s.

## Common superiority protocol
1. Install current stable incumbent and record version, OS, hardware, configuration and licensing. Build a representative task fixture with expected result. Include at least one strong free alternative.
2. Run same tasks with default and reasonably optimized settings, same machine and data. Measure completion, time, user actions, correctness, loss/recovery, resource use where relevant. Do not handicap the incumbent. Publish reproducible fixture and redacted raw results.
3. Observe at least 5 target users, alternating tool order. Directional discovery only, not statistically representative. Gate: at least 4/5 complete the job, zero severe safety defects, and either >=30% lower median task time or a verified material outcome that the tested alternative cannot achieve with reasonable effort. Do not generalize beyond tested job. App-specific gates are additional, not substitutes.
4. For commercial expansion, recruit 10-20 relevant prospects through exact problem queries, communities that allow outreach, or direct interviews. Ask for actual pilot/payment commitment rather than praise. Continue after at least 2 credible paid commitments or strong observed repeat usage with a concrete next pricing test. If 10 relevant users cannot identify meaningful pain or incumbent advantage, stop/pivot. No fabricated market estimates.
5. Record comparison evidence and failure cases in each app. Use one-time Pro pricing experiments ($9.99–$29.99 as initial hypotheses, not researched optimal prices) for durable offline value; subscriptions only with proven recurring service value. Core safety, export, undo and accessibility remain free.

## First seven days
Day 1: fix first-wave failed CI and qualify reference app. Day 2: create deterministic organizer crash/undo corpus, PATH resolution cases and port diagnostic scenarios. Day 3: install incumbent versions and record baseline. Days 4–5: implement one smallest differentiator per existing app. Days 6–7: run five target-user sessions for File Organizer, publish comparison evidence, decide continue/pivot. Do not begin 15 more implementations before this loop.

## Strongest counterargument
PowerToys and open-source incumbents can add these features, and free distribution beats a paid clone. Some users prefer scripting, and diagnostics can be one-off. The answer is not broader suites or more AI: prove a narrow task advantage, distribution channel and retention/pay signal; otherwise keep a useful utility free or retire it. No app should be released just to increase count.
