# Invoice Inbox: Microsoft Store listing, en-US (draft)

> **Superseded 2026-12-23.** Invoice Inbox was submitted with the text in [listing.json](../listing.json), not this draft; status is in the [tracker](../../../../docs/STORE_RELEASE_TRACKER.md). This draft stays as input for a later listing update.

> **Status, updated 2026-12-24:** Invoice Inbox was submitted on 2026-12-23 with [store/listing.json](../listing.json). Certification was canceled and resubmitted on 2026-12-24 with the corrected text ([PRODUCT.md](../../PRODUCT.md#store-claims-and-resubmission-text-2026-12-24)); the current text is the one in `listing.json` on main. This draft was not sent to the Store. Written 2026-12-23 from origin/main `525968b`. Every sentence of the store text has a row in [Claims and evidence](#claims-and-evidence); a sentence without a row must not be added. Owner decisions are in the [Owner checklist](#owner-checklist).

Rules followed: [store-listing.md](../../../../docs/agents/store-listing.md), [telemetry.md](../../../../docs/agents/telemetry.md) and [release checklist item 6](../../../../docs/releases/file-organizer.md).

## Listing record

| Field | Value |
| --- | --- |
| Market and locale | en-US only. Launch locales are an open decision (checklist 5). The 31 other locales are unreviewed AI drafts and are not used here. |
| Name | Candidate: **Invoice Inbox**. Owner decision. `displayName` in [app.foundry.json](../../app.foundry.json) still says "File Organizer", while the site and the release tracker say "Invoice Inbox". The Store name must equal the package display name. |
| Primary search phrase | **invoice organizer**. A hypothesis, not measured. Intent: Professional (store-listing.md, search intent table). |
| Buyer | Bookkeepers and small offices that hand a month of supplier invoices to a bookkeeper (brief [05](../../../../docs/products/briefs/05-file-organizer.md)). Not validated: no bookkeeper sessions have been run. |
| Competing alternative | Windows File Explorer and a spreadsheet, the status quo in the brief. The third-party tools in the brief (File Juggler, File Arbor, DropIt, Download Organizer) are not named in Store text or keywords. |
| Job that earns a separate listing | Turn a month of supplier invoices into confirmed, filed folders and a CSV for review. Competitive spec ID **5** (`docs/products/competitive-specs.json`, slug `file-organizer`, v2 name Invoice Inbox). |

## Store text (draft)

**Title:** Invoice Inbox

**Short description:** Confirm supplier invoices, file them by month with undo, and export a review CSV.

**Description:**

> Invoice Inbox turns a folder of supplier invoices into a confirmed, filed monthly handoff.
>
> Point it at one folder. It reads invoices with labelled fields in text files, PDFs of up to 5 pages and scanned images, using the OCR built into Windows. For PDFs and scans it pre-fills a value only where two OCR passes agree, and it shows the source row for every value. Anything it cannot read with confidence goes to you for review. Nothing is filed until you confirm it.
>
> Confirmed invoices are renamed into a folder for their month, and every rename is shown before anything moves. Each batch is recorded first, so Undo batches can put the original names back. A file is restored only if it is unchanged.
>
> Export handoff writes a CSV with one row per invoice: filed, confirmed but not filed, or not confirmed, with the reason for each. It is for review and is not an approved accounting import.
>
> - Reads text invoices, PDFs and scanned images on this PC
> - Shows the source of every value; you confirm each invoice
> - Holds back invalid values, changed files, names already filed and the same invoice twice
> - Remembers a supplier on this PC from its email, website, VAT ID or IBAN
> - Undo for each batch
> - The core invoice task works with the keyboard
> - Follows the Windows light and dark themes
>
> No ads. No account. Your invoices and their text are never uploaded. The app sends anonymous usage statistics (app opens, session length) to our own server. They are not linked to you and are not used for tracking. Turn them off in Settings.

**Search terms (draft; check the limit in the form):** invoice organizer, invoice filing, invoice reconciliation, supplier invoices, bookkeeping, monthly invoices, PDF invoices. Do not add "offline", "private" or "free" until their rows below are Ready, and do not name competitors.

**Screenshots (plan; real captures of the release candidate only):**
1. Confirm form with pre-filled values and their source rows.
2. Results list with held-back reasons after a partial batch.
3. Rename preview ("File confirmed") before anything moves.
4. Export handoff result with the reason column.
5. Undo batches after a batch.
6. Settings with "Share anonymous usage statistics".

Capture with `ui-capture.yml` from the release commit at 100% scale, en-US, light theme, neutral sample suppliers and no real names. Captures from this draft or mock-ups are not used.

**Icon and logos:** `store/assets` holds the 44, 150, 310 × 150 and StoreLogo PNGs. Owner review of the icon, and the similarity and trademark checks, are open ([assets README](../../assets/README.md)).

## Privacy declaration (draft labels)

Check each name in the Partner Center form. Declare usage data only: not linked to the user's identity, not used for tracking or advertising.

- **Privacy policy URL:** `https://runlumi.app/windows/privacy/`
- **App interactions:** app opens and session length.
- **App information:** app version, Windows version, processor type (x64 or ARM64), display language, and install channel (Microsoft Store or direct download).
- **Location, country level:** derived by the service from the connection; the IP address is not stored.
- **Device or other identifiers:** a random install identifier, deleted when the switch is turned off ([telemetry.md](../../../../docs/agents/telemetry.md)). **Owner decision.** store-listing.md says "declare no other data", but this identifier persists until opt-out or reinstall, and the site privacy page describes it. Recommended: declare it.
- **Purpose:** app usage analytics, the closest option offered. Not advertising, not tracking.
- Keep `internetClient`. The MSIX template declares it, and it exists only for these statistics.

Cross-check of the three sources that describe the data:

| Item | store-listing.md | telemetry.md | Site privacy page |
| --- | --- | --- | --- |
| App opens, session length | yes | yes | yes |
| App and Windows version, language, country | yes | yes | yes |
| Processor type, install channel | no | yes | yes |
| Install identifier | no | yes | yes (deleted on opt-out) |

The site privacy page is `site/src/components/PrivacyPage.astro`.

## Age rating, category, markets, price, support

- **Category:** Business is the likely choice (the site uses BusinessApplication). Owner decision.
- **Markets and age rating:** owner, in Partner Center.
- **Price:** no decision yet. See "Free, no subscription" in the claims table.
- **Support URL:** owner. The site entry has the path `invoice-inbox` (`site/src/data/apps.ts`); confirm the public URL before using it.
- **Minimum Windows version:** not defined in the repo. Decide it, then test it.

## Claims and evidence

Status key:
- **Ready:** evidence exists for the sentence as written.
- **Release check:** evidence exists on test or published builds. Repeat it on the release candidate before publishing.
- **Held:** a named gate or an owner decision comes first.
- **Do not use:** stronger than the evidence, or against a rule in this repo.

Evidence IDs are in [evidence.json](../../evidence.json). Every result there is `public: false`, so publishing any row also needs its entry made public (owner decision).

| Sentence | Status | Evidence and scope | Gate before use |
| --- | --- | --- | --- |
| Reads invoices with labelled fields in text files, PDFs of up to 5 pages and scanned images, using Windows OCR | Release check | 2026-12-15 PDF and scan reading ([PRODUCT.md](../../PRODUCT.md)); OCR drive on the published exe and the installed package (`outbound-traffic-pdf-and-scanned-invoices`). Synthetic invoices only. | Release-candidate run. Never claim accuracy. |
| For PDFs and scans, pre-fills a value only where two OCR passes agree | Ready | The rule, and the gate test that no OCR value is accepted without confirmation (PRODUCT.md, 2026-12-15). | None |
| Shows the source row for every value | Ready | Confirm form with source rows (2026-12-15 drive; `confirm-form-title-and-fields-visible`). | None |
| Holds back invalid values, changed files, names already filed and the same invoice twice, with the reason | Ready | Core tests for each hold-back, and the 2026-12-15 UI drive ([PRODUCT.md](../../PRODUCT.md)). | None |
| Nothing is filed until you confirm it | Ready | Filing tests; `keyboard-only-core-task`. | None |
| Every rename is shown before anything moves | Ready | "File confirmed shows every rename" (PRODUCT.md, 2026-12-15). | None |
| Each batch is recorded first, so Undo batches puts the original names back; a file is restored only if unchanged | Ready, with scope | Kill tests on the published exe and the installed package (`app-killed-mid-batch`, `app-killed-mid-invoice-filing`, `installed-msix-app-killed-mid-batch`, `installed-msix-app-killed-mid-invoice-filing`); undo on a full volume (`disk-full-volume`). Scope: ordinary process interruption on local fixed drives. | Do not write "power-cut safe" or "crash-proof"; power-loss atomicity is not proven. |
| The app does not overwrite files | Ready | Taken-name hold-back; the CSV export uses `File.Move(..., overwrite: false)` (`InvoiceReconciliation.cs`). | None |
| The app does not delete invoices | Ready, with scope | Source search 2026-12-23: the only `File.Delete` removes the app's own temporary CSV after a failed export (`InvoiceReconciliation.cs`). | Keep the word "invoices", not "files". |
| Remembers a supplier on this PC from its email, website, VAT ID or IBAN | Ready | Local file, never uploaded (PRODUCT.md, supplier memory, 2026-12-18). Synthetic benchmark: 209 of 240 suppliers pre-filled, 0 wrong. | No "clear" promise: there is no in-app control. |
| Export handoff writes a CSV with one row per invoice, its status and the reason | Ready | Handoff tests (rows, formula neutralisation, negative totals) and the handoff drives. | None |
| The CSV is for review and is not an approved accounting import | Ready | Dialog text `HandoffDialogBody` (en-US resources) and the source comments. | None |
| The core invoice task works with the keyboard | Release check | `keyboard-only-core-task`, `keyboard-focus-after-launch-filing-undo`, `keyboard-focus-after-preview-move-export-handoff`: 3 runs on the published exe, plus CI-runner drives. Narrator not tested. | Release-candidate run. Never say "screen reader" or "Narrator tested". |
| Follows the Windows light and dark themes | Release check | `light-dark-high-contrast` (CI runner, 96 dpi). | 150% and 200% scale not checked. |
| Follows Windows high contrast | Held | All four high-contrast schemes at 96 dpi, each applied and checked against its own theme file (`high-contrast-schemes`, 2026-12-25). The page background is black in the captures (PRODUCT.md, high contrast section). | 150% and 200% scale; the owner's decision on the page background. |
| Sends anonymous usage statistics (app opens, session length) to our own server; not linked to you; not used for tracking; can be turned off in Settings | Release check | Telemetry wiring is checked by `foundry validate`; the site privacy page describes the same data. | The owner supplies the production endpoint and key through protected CI secrets; then check the switch and the sends on the installed release build. |
| Your invoices and their text are never uploaded | Release check | No socket with invoices in any flow on the published exe and the installed x64 test package (`no-traffic-without-telemetry`, `installed-msix-app-outbound-traffic`, `outbound-traffic-pdf-and-scanned-invoices`). Telemetry sends counts only (telemetry.md allowlist). The app's network code is the telemetry library (`store-claims-source-review`). | Owner decides the wording. A release candidate with a test endpoint passed on 2026-12-24 (checklist 3, `release-candidate-outbound-test-endpoint`). |
| No ads | Release check | Source search 2026-12-23: no advertising or analytics code in `src/`, `shared/` or `Directory.Packages.props` (`store-claims-source-review`). | Check the packaged dependencies of the release build. |
| No account | Release check | Source search 2026-12-23: no sign-in or account code (`store-claims-source-review`). | As above. |
| Works offline | Held | The installed x64 test package completed the core flow with its firewall rule (`installed-msix-app-networking-blocked`). The store guide asks for radios off, a cold start, restart, recovery and export on the release build, A standard account under the same block also passed on the installed package (`networking-blocked-installed-standard-user`), but its profile was created by the worker's logon, not a cold start. Checklist 3 still lists the signed package and ARM64. | Checklist 3. The public site already says "Offline invoice organizer for Windows" (owner checklist, item 3). |
| Private | Held | Storage is local. The supplier memory cannot be viewed or cleared in the app, and the journal location is an owner decision. Deletion and backups are not verified. | store-listing.md privacy row. |
| Free, no subscription, a price | Held | No pricing decision. The brief's $29.99 is an untested hypothesis. | Owner decision. |
| Faster than Explorer or the named organizers; saves a percentage of time | Do not use | No timed comparison has been run (checklist 1). The keystroke count (72 against 267) is one synthetic inbox, not a timed study. | Checklist 1 benchmark. |
| Accurate extraction; a percentage of correct values | Do not use | The ≥99% auto-proposal gate was withdrawn after the GitHub runner's OCR misread values (PRODUCT.md, negative results). | None while withdrawn. |
| Trusted or used by bookkeepers; testimonials | Do not use | No bookkeeper sessions have been run (brief 05). | Checklist 1. |
| Works on ARM64 | Held | The ARM64 test package installs, launches, updates and uninstalls on a GitHub windows-11-arm runner (virtual machine, smoke only, 2026-12-25). The drives, networking, a physical ARM64 PC and the Store package have not run (checklist 2 and 3). | Checklist 2, 3 and 6. |
| Localized into 31 languages | Do not use | 31 unreviewed AI drafts (checklist 5). | Launch-locale review. |
| Screen-reader ready; accessible to everyone | Do not use | Narrator and 150% and 200% scale are not tested (checklist 4). | Checklist 4. |
| You can clear what it remembers at any time | Do not use | No in-app view or clear for the supplier memory (PRODUCT.md, supplier memory, "Not verified"). | Build the control first. |
| Never loses a file; crash-proof; power-cut safe | Do not use | Tests cover ordinary process kills and a full disk, not power loss. | Scope any claim to the tests. |
| Works on Windows 10 and Windows 11 | Held | The repo has no supported-version statement. | Owner decision and tests. |

## Verification of this draft

- Facts come from origin/main `525968b`: the PRODUCT.md sections named above, `evidence.json`, the source searches of 2026-12-23 (recorded as `store-claims-source-review`), `site/src/data/apps.ts` and `site/src/components/PrivacyPage.astro`.
- No Partner Center access was used. Nothing was submitted, reserved, published or sent.

## Owner checklist

In order. The submission is in certification; these items are still open.

1. Partner Center: the account exists (owner, 2026-12-23). Confirm vetting and agreement acceptance in Partner Center ([STORE_ACCOUNT_SETUP](../../../../docs/STORE_ACCOUNT_SETUP.md)).
2. Name: reserved with the first submissions (Store ID in the [tracker](../../../../docs/STORE_RELEASE_TRACKER.md)). Check that `displayName` in `app.foundry.json` ('File Organizer') matches the name Partner Center shows; the tracker says 'Invoice Inbox'. The trademark and similarity search for the name and the icon is not done.
3. Review the public site entry in `site/src/data/apps.ts` (`file-organizer`, path `invoice-inbox`). Its phrase "Offline invoice organizer for Windows" states offline before the release-build check (checklist 3). Either drop "offline" from the phrase until that check passes, or keep it and label it a design goal, as the site's own note already does.
4. Decide the privacy declaration: the install identifier, the processor type and the install channel. Update store-listing.md's "declare no other data" list to match telemetry.md and the site privacy page.
5. Decide which evidence entries become public. Every current result is `public: false`.
6. Supply the production telemetry endpoint and key only through protected CI secrets, never in chat or in a file. Then run the release candidate with them allowed for the outbound check (checklist 3).
7. Decide whether the supplier memory needs a view and clear control before the privacy copy is used. Decide whether the undo journal may stay in the package's LocalCache, which an uninstall may remove.
8. Decide pricing, the "free" and "no subscription" wording, the markets and the category.
9. Choose the launch locales (checklist 5). This listing is English only until then.
10. Provide the support URL, the age-rating answers and the minimum Windows version.
11. Once a release candidate exists, capture the six screenshots from its build with `ui-capture.yml`, check each against the claims table, and review the icon.
12. Submit only with your authorization. The "Submit to the Store" action is yours; the loop does not submit.
