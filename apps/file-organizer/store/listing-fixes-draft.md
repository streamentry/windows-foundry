# Invoice Inbox: proposed listing fixes (draft)

**Status: applied to [listing.json](listing.json) on 2026-12-24 (see [PRODUCT.md](../PRODUCT.md#store-claims-and-resubmission-text-2026-12-24)). Submitted to Partner Center on 2026-12-24 (In certification).** The rest of this page is the 2026-12-23 proposal. The submitted text was [listing.json](listing.json) as it stood on 2026-12-23. Partner Center shows "Waiting to be released" (read only, 2026-12-23). The Store submission guide says that label means certification is not finished yet ([store-submission](../../../docs/agents/store-submission.md), section 5). Nothing in this draft was sent to Partner Center or to the site.

The guide's documented way to correct a submission is to choose Cancel certification, correct it and submit again (same section). It does not describe a listing-only edit during certification.

Each fix rests on code or docs checked on 2026-12-23 (origin/main). Where a claim still needs a release-build check, the wording stays and the gate is named.

## 1. Flagged claims

| # | Submitted text | Problem | Proposed text | Evidence | Gate or decision |
| --- | --- | --- | --- | --- | --- |
| 1 | "Never deletes or overwrites a file" (feature 6); "Deletes or overwrites a file" (site "never" list) | Too broad. The app never overwrites or deletes an invoice. It does replace its own supplier-memory file through a temporary file, and a failed CSV export removes its own temporary file. | "Never overwrites or deletes an invoice." | Journal moves and the CSV export use `overwrite: false` (`MoveJournal.cs` lines 95, 201, 333; `InvoiceReconciliation.cs` line 231). The only `File.Delete` removes the app's temporary report (`InvoiceReconciliation.cs` line 239). The supplier memory is written with `overwrite: true` (`SupplierMemory.cs` line 110), and it is the app's own file. | None. |
| 2 | "Remembers suppliers by their email address or website" (feature 5; site bullet) | Incomplete. The app also keys suppliers by VAT or tax IDs and IBANs. | "Remembers suppliers on this PC by their email address, website, VAT ID or IBAN." | Sender keys in `SupplierMemory.cs` (line 7 and the key rules at lines 24 to 40); PRODUCT.md, supplier memory (2026-12-18). | None. |
| 3 | "Your documents are read on your PC and are never uploaded." | The evidence covers test builds only: no socket with invoices on the published exe or the installed x64 test package. The store build carries the telemetry endpoint, and that build has not been checked. | Keep the sentence. | `no-traffic-without-telemetry`, `installed-msix-app-outbound-traffic`, `outbound-traffic-pdf-and-scanned-invoices` (not public). | Gate: the release-candidate outbound check with a test endpoint passed on 2026-12-24 (checklist 3). The owner decides the wording. |
| 4 | "No ads and no account" (last line of the description) | A source search only: no ads, analytics or sign-in code in `src/`, `shared/` or `Directory.Packages.props`. The packaged dependencies have not been inspected. | Keep the sentence. | `store-claims-source-review` (not public). | Gate: inspect the packaged dependencies of the release build. |
| 5 | "Free" (price "free" in `listing.json`; "Free, with no ads and no account." in the description) | Under the 2026-12-23 AGENTS.md rule, agents may set the price to free unless the app's docs say otherwise. The core is free. The brief's $29.99 test is for future watched-inbox features and is untested. | Keep "free" and the sentence. | AGENTS.md, "Store declarations: agents may decide"; brief 05 (`docs/products/briefs/05-file-organizer.md`). | Agent decision: keep free. A paid price is the owner's decision. |
| 6 | "Offline invoice organizer for Windows" (site phrase, `site/src/data/apps.ts` line 52) | States offline use before the release-build offline check (checklist 3). The site's own note already calls offline a design goal. | "Invoice organizer for Windows" | The phrase appears once under `site/`, with no translations. | Owner decision. The site deploys on merge to main. |
| 7 | Package display name "File Organizer" (`displayName` in `app.foundry.json`) vs "Invoice Inbox" (tracker row, Partner Center product list) | The names differ. | Owner to choose: keep "File Organizer" for the package, or change `displayName` to "Invoice Inbox" in the next package. | `store_identity` in `tools/foundry_msix.py` takes the Store package's display name from `displayName`. | Owner decision. A change needs a new package and probably a new submission. Whether certification accepts the mismatch is unverified. |
| 8 | Short description: "a checked, filed monthly handoff" | "Checked" suggests the app verifies values. It pre-fills values, and the user confirms each one. | "Turn a folder of invoices into a confirmed, filed monthly handoff. Reads PDFs and scans on your PC and shows you every rename before anything moves." | The confirm flow (PRODUCT.md, 2026-12-15). | None. Optional wording fix. |
| 9 | Feature 2: "Fills in a value only when two readings agree" | Labelled text invoices are read directly. The two-reading rule covers PDFs and scans only. | "For PDFs and scans, fills in a value only when two readings agree; unclear dates, currencies and totals go to review." | PRODUCT.md, 2026-12-15 (two OCR passes). | None. Optional wording fix. |
| 10 | Privacy declaration: the usage-data list in store-listing.md omits the processor type, install channel and install identifier that telemetry.md and the site privacy page describe. | Incomplete for the data the app sends. | Declare the items the privacy page lists: app opens, session length, app and Windows version, processor type, display language, install channel, country, and the random install identifier. None is linked to identity or used for tracking. | telemetry.md; `site/src/components/PrivacyPage.astro`. | Agent decision: when unsure, disclose more (AGENTS.md). Check Partner Center's categories in the form. |

## 2. Checked this run and kept

- The `restrictedCapabilities` reason ("runs with the user's normal rights ... installs no service, driver or startup task"). A text search found no service, startup-task or run-key code in `apps/file-organizer/src`, `libs` or `shared`, and no StartupTask in the MSIX template. No elevation request (`requestedExecutionLevel`) appears in the manifests searched. Keep.
- Feature 1, feature 3, feature 4, the keywords, the category, the privacy policy URL, `usesPersonalInformation` and the age rating: no change.

## 3. Proposed `listing.json` values

Short description:

> Turn a folder of invoices into a confirmed, filed monthly handoff. Reads PDFs and scans on your PC and shows you every rename before anything moves.

Features, in order:

1. Reads PDFs (up to 5 pages) and scanned images with the text recognition built into Windows
2. For PDFs and scans, fills in a value only when two readings agree; unclear dates, currencies and totals go to review
3. Shows every rename before anything moves
4. Files confirmed invoices by month as date, supplier and invoice number
5. Remembers suppliers on this PC by their email address, website, VAT ID or IBAN
6. Never overwrites or deletes an invoice

Description: unchanged. Its last line, "Free, with no ads and no account.", stays, because price free is an agent decision under AGENTS.md (decision 1 below).

Before the next submission, two gates apply: the release-candidate outbound check (claim 3, passed on 2026-12-24 against a test endpoint) and the packaged-dependency check (claim 4).

## 4. Site changes (not applied)

In the `file-organizer` entry of `site/src/data/apps.ts`:

- `phrase`: "Offline invoice organizer for Windows" becomes "Invoice organizer for Windows".
- The "today" bullet "Remembers suppliers by their email address or website, so letterhead-only names need typing once." becomes "Remembers suppliers on this PC by their email address, website, VAT ID or IBAN, so letterhead-only names need typing once."
- The "never" item "Deletes or overwrites a file" becomes "Deletes or overwrites an invoice".

Merging to main deploys the site, so this needs your go-ahead.

## 5. Decisions and actions

1. **Price:** keep free. Under the 2026-12-23 rule in AGENTS.md, agents may set the price to free unless the app's docs say otherwise. The brief's core (manual review, undo and local export) is free. Its $29.99 test is for future watched-inbox features and is untested. A paid price is the owner's decision.
2. **Package display name:** keep "File Organizer", or change `displayName` to "Invoice Inbox" in the next package.
3. **Site phrase:** drop "Offline" (proposed here), or keep it as a design goal.
4. **Live listing:** cancelling certification, correcting the submission and submitting again is the documented path (store-submission.md, section 5). The guide does not describe changing a listing during certification, and it does not say how long a resubmission takes. Owner decision.
5. **Gates:** the release-candidate outbound check passed on 2026-12-24 (claim 3); run the packaged-dependency check before the next submission.
6. **Privacy declaration:** under the same AGENTS.md rule, when unsure, disclose more. Declare the items in row 10 and check Partner Center's categories in the form.

## 6. Not done here

- Nothing was submitted, cancelled, edited in Partner Center, or changed on the site. `listing.json` is unchanged, so it still matches the submitted text.
