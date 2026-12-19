# Competitive research V2 — 2026-12-12

Prior V1 specs confused already-existing features with gaps. This revision uses narrower end-to-end jobs, stronger incumbent baselines and adversarial acceptance fixtures. Research only: vendor/project documentation and a few self-reported community examples; no installed-product comparison, user interviews, market size or keyword volumes. No claim that any proposed wedge is unique or already superior.

## Index
| ID | Product | Brief |
| --- | --- | --- |
| 1 | Project Recovery | [Specification](briefs/01-workspace-restore.md) |
| 2 | QuietBar Travel | [Specification](briefs/02-deskbar.md) |
| 3 | Desktop Reset | [Specification](briefs/03-desktop-organizer.md) |
| 4 | Explorer Doctor | [Specification](briefs/04-context-menu-manager.md) |
| 5 | Invoice Inbox | [Specification](briefs/05-file-organizer.md) |
| 6 | Document Finder for Scanned Archives | [Specification](briefs/06-local-search.md) |
| 7 | Private ClipBox | [Specification](briefs/07-clipbox.md) |
| 8 | Photo Rescue Import Review | [Specification](briefs/08-duplicate-finder.md) |
| 9 | Project Handoff (track of #1) | [Specification](briefs/09-workspace-restore.md) |
| 10 | Bilingual Technical Dictation | [Specification](briefs/10-local-dictation.md) |
| 11 | Intentional Focus | [Specification](briefs/11-focus-blocker.md) |
| 12 | Reliable Checklist Macro | [Specification](briefs/12-macro-recorder.md) |
| 13 | Explorer Support Profiles (track of #4) | [Specification](briefs/13-context-menu-manager.md) |
| 14 | Document Change Evidence | [Specification](briefs/14-local-ai-workbench.md) |
| 15 | Command Doctor | [Specification](briefs/15-path-lens.md) |
| 16 | API Regression Capsule | [Specification](briefs/16-dev-proxy.md) |
| 17 | Bug Report Capsule | [Specification](briefs/17-screen-clip.md) |
| 18 | Marketplace Delivery Converter | [Specification](briefs/18-batch-converter.md) |
| 19 | Quiet Theme (hold) | [Specification](briefs/19-theme-schedule.md) |
| 20 | Port Doctor | [Specification](briefs/20-port-lens.md) |

## Portfolio decisions
- P0: improve existing source prototypes #5 Invoice Inbox, #15 Command Doctor, #20 Port Doctor. These are not release-ready. Prioritize read-only review/diagnostic workflows before state-changing automation.
- Next commercial test: #18 Marketplace Delivery Converter. Then #17 Bug Report Capsule, #6 scanned-document evidence, #10 bilingual dictation and #8 photo import audit. These are hypotheses based on clarity of job and benchmarkability, not market ranking.
- #9 and #13 remain feature tracks of #1 and #4; no duplicate executables. #19 remains HOLD. #2, #3, #4, #11, #12 and #14 must show concrete demand before costly development. Never create 20 generic clones.

## Superiority contract
Compare actual completed job against strongest free and paid incumbent (where appropriate). Freeze fixture and scoring before trials; record incumbent configuration, OS build, x64/ARM64, hardware, runtime, versions, input licensing and any failures. Same operator/task/order-balanced trial; require no critical safety regression, >=30% median task-time reduction or a measurable outcome gap, and app-specific gate. Five real target-user observations are discovery, not proof. Do not claim broad superiority, speed, safety, or uniqueness based on docs or unrun fixtures.

## UX direction
One primary workflow, native keyboard support, icon with accessible label and tooltip, progressive disclosure, single obvious next action, preview before consequential changes, inspectable error/recovery. Default to local processing and no account; only anonymous usage statistics are sent, with a Settings switch (docs/agents/telemetry.md); explicit downloads for models. Keep safety, accessibility, export and recovery free.

## Next executable experiment
Run a synthetic 30-case Command Doctor or Port Doctor fixture and a 300-document Invoice Inbox corpus before adding broad platform modules. Recruit 5 real bookkeepers and observe their current monthly handoff; do not start full PDF extraction or payments until the smallest manual prototype proves value. Benchmark #18 with a 200-image fixture and an existing XnConvert/Caesium setup. Publish negative results. Use exact-problem landing-page keywords as hypotheses, not fabricated SEO estimates. Continue a paid product only with credible commitments or repeat task use; otherwise offer free or retire it.
