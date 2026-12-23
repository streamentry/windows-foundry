# Microsoft Store release tracker

Inventory checked 2026-12-23 from all 19 `apps/*/app.foundry.json` manifests. Count a project as published only after its public Microsoft Store listing is live and its URL is recorded here. Product qualification evidence and next gates are tracked in [the portfolio completion tracker](products/COMPLETION_TRACKER.md).

## Portfolio status

- Published: **0 / 19 projects**. A project counts only after its public listing is live.
- Partner Center: 17 reserved names, identities and first submissions (2026-12-23). The owner chose to submit all 17 although no app met every release gate below; the open gates stay open. `reference-counter` and `theme-schedule` stay out.
- Each app's identity is in `apps/<slug>/store/identity.json`; its listing text, declarations and capability reasons are in `apps/<slug>/store/listing.json`. Not done: a name or trademark search, and any run on a real ARM64 PC.
- The owner selected a Company Partner Center account. It can submit apps; its vetting status still read Pending on 2026-12-23. See [account setup](STORE_ACCOUNT_SETUP.md).
- Platform canary evidence (`reference-counter`, test flavor, not a Store package): CI run [50202959829](https://github.com/streamentry/windows-foundry/actions/runs/50202959829) at `4249131` built x64 and ARM64 MSIX packages, temporarily test-signed the x64 package, then installed, launched, updated to the next patch version, relaunched and uninstalled it on the GitHub Windows runner (smoke script fails the job on any failed step). ARM64 was built only, not installed. Store-flavor packaging, Partner Center identity and certification remain unverified.
- `reference-counter` is internal and `theme-schedule` is on commercial HOLD. They remain visible in this tracker; neither is currently eligible for a public Store submission.
- Follow the product-first release sequence in [the roadmap](ROADMAP.md): qualify the platform canary, then Invoice Inbox, then consider further products against their individual gates. Do not reserve names more than three months before a near-term submission.

## App-by-app status

| App slug | Display name | Manifest status | Store state |
| --- | --- | --- | --- |
| `batch-converter` | Marketplace Delivery Converter | beta | Draft: forms complete, package pending. Store ID `9MV7RNPLFP0G`, submission `1152921505702806438`, version 1.0.0 |
| `clipbox` | Private ClipBox | beta | Draft: forms complete, package pending. Store ID `9MW4XF2PDTSC`, submission `1152921505702806250`, version 1.0.0 |
| `context-menu-manager` | Explorer Doctor | beta | Draft: forms complete, package pending. Store ID `9NDQKN99RP2B`, submission `1152921505702806662`, version 1.0.0 |
| `deskbar` | QuietBar Travel | beta | Draft: forms complete, package pending. Store ID `9NDVWX1845SP`, submission `1152921505702806377`, version 1.0.0 |
| `desktop-organizer` | Desktop Reset | beta | Draft: forms complete, package pending. Store ID `9PJGF4RSCV3D`, submission `1152921505702806574`, version 1.0.0 |
| `dev-proxy` | API Regression Capsule | beta | Draft: forms complete, package pending. Store ID `9NXW5H08MWH9`, submission `1152921505702806453`, version 1.0.0 |
| `duplicate-finder` | Photo Rescue | beta | Draft: forms complete, package pending. Store ID `9MTSBJ16FLPQ`, submission `1152921505702806401`, version 1.0.0 |
| `file-organizer` | Invoice Inbox | beta | **In certification** since 2026-12-23. Store ID `9P4B0ZPH9GCH`, submission `1152921505702806357`, version 1.0.0 |
| `focus-blocker` | Intentional Focus | beta | Draft: forms complete, package pending. Store ID `9P3SW2RBL9RV`, submission `1152921505702806691`, version 1.0.0 |
| `local-ai-workbench` | Document Change Evidence | beta | Draft: forms complete, package pending. Store ID `9P64947KZWXN`, submission `1152921505702806831`, version 1.0.0 |
| `local-dictation` | Bilingual Dictation | beta | Draft: forms complete, package pending. Store ID `9P6MTKWLV60D`, submission `1152921505702806832`, version 1.0.0 |
| `local-search` | Scanned Document Finder | beta | Draft: forms complete, package pending. Store ID `9NV9DCX97KT6`, submission `1152921505702806692`, version 1.0.0 |
| `macro-recorder` | Reliable Checklist Macro | beta | Draft: forms complete, package pending. Store ID `9NSDFP45TLHV`, submission `1152921505702806575`, version 1.0.0 |
| `path-lens` | Command Doctor | beta | Draft: forms complete, package pending. Store ID `9N1WL71R54R6`, submission `1152921505702806770`, version 1.0.0 |
| `port-lens` | Port Doctor | beta | Draft: forms complete, package pending. Store ID `9P8Z1JP7G4X2`, submission `1152921505702806660`, version 1.0.0 |
| `reference-counter` | Reference Counter | internal | Platform canary only; no public listing |
| `screen-clip` | Bug Report Capsule | beta | Draft: forms complete, package pending. Store ID `9N688BBV2TH2`, submission `1152921505702806251`, version 1.0.0 |
| `theme-schedule` | Quiet Theme | prototype | Commercial HOLD; no public listing |
| `workspace-restore` | Project Recovery | beta | Draft: forms complete, package pending. Store ID `9NHWZGPL7SGB`, submission `1152921505702806711`, version 1.0.0 |

When an app is approved for submission, update its row with its exact reserved name and package identity, package and installation evidence, submission ID, certification result and public listing URL. Copy identity values from Partner Center; never infer them from the app slug or `appId`. Keep credentials and recovery codes out of this tracker.

## Branch reconciliation (2026-12-18)
Main was at cdc4f7c with 29 unmerged branches on GitHub. Every product branch held app work main lacked; 19 did not merge cleanly.

- **Merged into `integration/product-sync`** (each branch first brought up to date with main and pushed; then combined, validated, every affected app's tests run and its WinUI project built in Release with 0 warnings): Invoice Inbox (with platform localization), QuietBar, Bilingual Dictation, ClipBox, Desktop Reset, Explorer Doctor, Intentional Focus, Reliable Checklist Macro, Project Recovery, API Regression Capsule (dev-proxy), Document Change Evidence (local-ai-workbench). Conflicts were in shared progress docs (both sides kept) and two button labels where main had only added an accessible name to the old label. One build break found: main's WinUI icon helper was compiled into QuietBar's plain Win32 experiment; it is now limited to `UseWinUI` projects.
- **Competing implementations, owner decision needed.** Main has since merged a separate PR for the same feature, so these are alternatives, not extensions. Test counts are `[Fact]`/`[Theory]` attributes in the app's tests.

| Branch | App | Main's version | Branch tests / main tests | Only on the branch |
| --- | --- | --- | --- | --- |
| products/bug-capsule-redaction | screen-clip | PR 22 (bug-capsule) | 13 / 15 | separate window capture, redaction and area code |
| products/command-doctor-resolution | path-lens | PR 19 (command-doctor) | 21 / 25 | CommandResolver, PowerShell built-ins; superseded by the resolver branch below |
| products/command-doctor-resolver | path-lens | PR 19 (command-doctor) | 26 / 25 | Resolution and SessionReport, en-US resources, measured shell fixtures |
| products/delivery-converter-verified | batch-converter | PR 21 (delivery-contract) | 8 / 20 | damaged-JPEG gate fixtures and drive script |
| products/document-finder-scans | local-search | PR 23 (scanned-evidence) | 21 / 17 | DocumentIndex, IdMatcher, ScanReader |
| products/photo-rescue-archive-tree | duplicate-finder | PR 24 (photo-import-review) | 13 / 13 | VisualSignature, edited-copy audit, Czkawka benchmark |
| products/port-doctor-verdicts | port-lens | PR #17 (port-doctor-reservations) | 17 / 27 | measured scenario fixtures, TCPView/netstat comparison |

**Resolved 2026-12-19:** the owner chose to port. Each branch's evidence and missing pieces were ported onto main's version, one app per PR, each with its own tests, CI and a Native AOT x64 launch check, and merged: Port Doctor #33 (88 measured real-socket cases replayed; dual-mode `[::]` listener wrongly reported InUse, now Unknown), Command Doctor #34 (33 recorded real-shell cases; 4 confidently wrong answers fixed: padded PATH entries, cmd internal commands, extensionless files in PowerShell, false stale-session warning), Bug Report Capsule #35 (21 redaction regression cases; drag-to-mask could miss the bottom row through a single-axis scale), Delivery Converter #36 (truncated JPEG sources were delivered as PASS; now refused), Photo Rescue #37 (visual-signature fallback: held-out edited copies 93/100 to 100/100; EXIF-rotated photos never matched their re-saves), Document Finder #38 (four guarded OCR-tolerant rules: branch fixture recall 89.6% to 95.3% on fresh seeds, 0 wrong first hits). Branch-only engines, UI rewrites and unmeasured claims were left out; competitor numbers not re-run are labelled as the branch's run in each PRODUCT.md. The seven branches are kept on GitHub (not deleted) and add nothing further that main lacks beyond what each PR lists as left out.
- **Docs and platform branches:**
  - docs/user-study-kit: brought up to date and merged here.
  - platform/winui-publish-resources: superseded. Main's 94bd270 fixes the same launch crash (publishes each app's .pri/.xbf and launch-checks the build); the branch can be closed.
  - docs/long-tail-500-aso and docs/offline-first-strategy: both rewrite AGENTS.md (the agent contract) and are left for the owner; the second also adds an idea registry under ideas/ and conflicts with main.
  - PR #31 (platform/msix-install-smoke) and PR #30 (products/invoice-inbox-release-readiness) remain open on their own.

