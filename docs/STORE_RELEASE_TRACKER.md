# Microsoft Store release tracker

Inventory checked 2026-12-18 from all 19 `apps/*/app.foundry.json` manifests. Count a project as published only after its public Microsoft Store listing is live and its URL is recorded here. Product qualification evidence and next gates are tracked in [the portfolio completion tracker](products/COMPLETION_TRACKER.md).

## Portfolio status

- Published: **0 / 19 projects**.
- Partner Center identities, reserved names, submissions and Store product IDs: **0**.
- Every app manifest currently selects `velopack` only. None has a Store identity file or app-specific Store manifest.
- The owner selected a Company Partner Center account; enrollment, verification and agreement acceptance are pending. See [account setup](STORE_ACCOUNT_SETUP.md).
- Platform canary evidence (`reference-counter`, test flavor, not a Store package): CI run [50202959829](https://github.com/streamentry/windows-foundry/actions/runs/50202959829) at `4249131` built x64 and ARM64 MSIX packages, temporarily test-signed the x64 package, then installed, launched, updated to the next patch version, relaunched and uninstalled it on the GitHub Windows runner (smoke script fails the job on any failed step). ARM64 was built only, not installed. Store-flavor packaging, Partner Center identity and certification remain unverified.
- `reference-counter` is internal and `theme-schedule` is on commercial HOLD. They remain visible in this tracker; neither is currently eligible for a public Store submission.
- Follow the product-first release sequence in [the roadmap](ROADMAP.md): qualify the platform canary, then Invoice Inbox, then consider further products against their individual gates. Do not reserve names more than three months before a near-term submission.

## App-by-app status

| App slug | Display name | Manifest status | Store state |
| --- | --- | --- | --- |
| `batch-converter` | Marketplace Delivery Converter | prototype | Not qualified; no identity or submission |
| `clipbox` | Private ClipBox | prototype | Not qualified; no identity or submission |
| `context-menu-manager` | Explorer Doctor | prototype | Not qualified; no identity or submission |
| `deskbar` | QuietBar Travel | prototype | Not qualified; no identity or submission |
| `desktop-organizer` | Desktop Reset | prototype | Not qualified; no identity or submission |
| `dev-proxy` | API Regression Capsule | prototype | Not qualified; no identity or submission |
| `duplicate-finder` | Photo Rescue | prototype | Not qualified; no identity or submission |
| `file-organizer` | File Organizer / Invoice Inbox | prototype | First product candidate. en-US listing draft in `apps/file-organizer/store/listing/en-US.md` (2026-12-23; not submitted; name not reserved). Product, safety, accessibility and store-build gates remain open |
| `focus-blocker` | Intentional Focus | prototype | Not qualified; no identity or submission |
| `local-ai-workbench` | Document Change Evidence | prototype | Not qualified; no identity or submission |
| `local-dictation` | Bilingual Dictation | prototype | Not qualified; no identity or submission |
| `local-search` | Document Finder | prototype | Not qualified; no identity or submission |
| `macro-recorder` | Reliable Checklist Macro | prototype | Not qualified; no identity or submission |
| `path-lens` | Path Lens / Command Doctor | prototype | Not qualified; no identity or submission |
| `port-lens` | Port Lens / Port Doctor | prototype | Not qualified; no identity or submission |
| `reference-counter` | Reference Counter | internal | Platform canary only; no public listing |
| `screen-clip` | Bug Report Capsule | prototype | Not qualified; no identity or submission |
| `theme-schedule` | Quiet Theme | prototype | Commercial HOLD; no public listing |
| `workspace-restore` | Project Recovery | prototype | Not qualified; no identity or submission |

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

