# Microsoft Store release tracker

Inventory checked 2026-12-18 from all 19 `apps/*/app.foundry.json` manifests. Count a project as published only after its public Microsoft Store listing is live and its URL is recorded here. Product qualification evidence and next gates are tracked in [the portfolio completion tracker](products/COMPLETION_TRACKER.md).

## Portfolio status

- Published: **0 / 19 projects**.
- Partner Center identities, reserved names, submissions and Store product IDs: **0**.
- Every app manifest currently selects `velopack` only. None has a Store identity file or app-specific Store manifest.
- The owner selected a Company Partner Center account; enrollment, verification and agreement acceptance are pending. See [account setup](STORE_ACCOUNT_SETUP.md).
- `reference-counter` is internal and `theme-schedule` is on commercial HOLD. They remain visible in this tracker; neither is currently eligible for a public Store submission.
- Follow the product-first release sequence in [the roadmap](ROADMAP.md): qualify the platform canary, then Invoice Inbox, then consider further products against their individual gates. Do not reserve names more than three months before a near-term submission.

## Packaging readiness audit (main `cdc4f7c`, 2026-12-18)

Checked from the repository tree against the Store-flavor gate in `tools/foundry_msix.py` and the language rules in `AGENTS.md`. A row passes the packaging gate only when every item below is present; none does yet.

| Requirement | Apps meeting it on main | Gap |
| --- | --- | --- |
| Manifest status `beta` or `ready` | 0 / 19 | 17 are `prototype`, `reference-counter` is `internal`. Promotion follows each app's product gates, not packaging. |
| `msix` in the manifest packaging list | 0 / 19 | All select `velopack` only. Add `msix` per app when it qualifies. |
| Partner Center identity (`store/identity.json`) | 0 / 19 | Needs owner enrollment, then values copied from Partner Center. |
| Store tile artwork (`store/assets`, 4 PNGs) | 18 / 19 | `theme-schedule` has none (commercial HOLD). The files exist; this audit did not check their review record or similarity check in each `assets/README.md`. |
| User-visible text in localization resources | 0 / 19 | No app has `.resw`/`.resx` resources; strings are in code and XAML. Needs a shared AOT-safe resource approach (its own platform PR) and then per-app migration toward the 31-locale target. |

Unmerged product branches hold later work for several apps; this audit counts only `main`.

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
| `file-organizer` | File Organizer / Invoice Inbox | prototype | First product candidate; product, safety and recovery gates remain open |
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
