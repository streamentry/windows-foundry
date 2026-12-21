# Invoice Inbox (`file-organizer`): first release checklist

The focus app (see [one release at a time](../agents/product-selection.md#one-release-at-a-time)). Status on 2026-12-19: prototype, 0 releases. Tick an item only with linked evidence; see [the release checklist rules](README.md).

## 1. Product gate: much better, measured
- [ ] Observe five real bookkeepers or small-office users on their own monthly handoff ([USER_STUDY_KIT](../products/USER_STUDY_KIT.md)); record task time, errors and blockers.
- [ ] Benchmark the same synthetic inbox against Explorer plus a spreadsheet and a popular organizer: ≥30% less median handoff time, zero lost or overwritten files ([brief](../products/briefs/05-file-organizer.md)).
- [ ] Record negative results and the accepted trade-offs in PRODUCT.md.

## 2. Data safety and recovery
- [ ] Windows CI green on the release commit for x64 and ARM64 Native AOT ([ROADMAP P0](../ROADMAP.md#product-p0--file-organizer--invoice-inbox)).
- [ ] Kill the process at each journal boundary (intent, rename, finish, restore) on a real install; restart, undo and compare hashes and paths. The journal itself passes a real process kill at every intent, move, pre-finish and restore boundary, with recovery from another process (10 tests, 2026-12-19, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#process-kill-at-each-journal-boundary-2026-12-19)). The published x64 app, driven through its window, was killed mid-move and mid-undo and recovered every file after relaunch (3 runs, 2026-12-20, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#real-app-killed-mid-batch-through-its-window-2026-12-20)). Killed during invoice filing (renaming into `Filed\YYYY-MM`) and during its undo, it recovered every invoice (3 runs of 250, 2026-12-20, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#real-app-killed-during-invoice-filing-2026-12-20)). Remaining: the same on an installed package (MSIX or Velopack) and ARM64.
- [ ] Disk full, permission denied, junction and cloud-placeholder cases behave as documented. Junction, permission-denied and file-in-use cases pass on real NTFS (10 tests, 2026-12-19, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#junction-permission-and-file-in-use-cases-on-real-ntfs-2026-12-19)); Files whose content is not on this PC (Offline and recall attributes) are now never read, hashed or moved: 13 tests, 2026-12-19, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#cloud-placeholders-onedrive-files-on-demand-2026-12-19). Remaining: disk full, and a check with a real OneDrive placeholder.

## 3. Offline and privacy (required before any offline or privacy claim)
- [ ] [Offline release checks](../ROADMAP.md#offline-release-checks) on the signed package: fresh install with networking blocked, standard user, cold start, full flow, restart, recovery and export.
- [ ] Outbound-traffic capture during launch, use and recovery shows no unexpected endpoint; record it in PRODUCT.md. The published x64 app built without telemetry values opened no socket through invoice filing, both CSV exports, undo, restart and idle (4 runs, 2026-12-20, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#outbound-traffic-during-launch-use-and-recovery-2026-12-20)); a control build pointed at an unreachable endpoint is caught. Remaining: the release candidate with its telemetry endpoint allowed, the installed package, ARM64 and PDF/scan invoices.

## 4. Accessibility and design
- [ ] Keyboard-only core task, visible focus, Narrator order, light/dark/high contrast at 100/150/200% ([DESIGN_SYSTEM acceptance](../DESIGN_SYSTEM.md)). The published x64 app passes a keyboard-only drive of the core task with real key presses: read, confirm with Enter (including a typed missing supplier), Escape, file, undo and Settings, with focus always on a named control (3 runs, 2026-12-20, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#keyboard-only-core-task-2026-12-20)). Two defects it found are fixed: focus jumped to Settings after a batch was read, and Enter in a field did not confirm. Focus after launch, filing, cancel and undo now lands on the next useful control and is asserted by the drive (3 runs, 2026-12-20, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#focus-after-launch-filing-and-undo-2026-12-20)). Focus after Preview, Move, Export and Save handoff (including Escape on each dialog) lands on the next useful control or back on the pressed button, asserted by the same drive on GitHub's Windows runner with the window maximized (2026-12-21, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#focus-after-preview-move-export-and-save-handoff-2026-12-21)). Light theme, dark theme and high contrast pass from the real window image: the window follows the app theme and, in high contrast, uses only system colors; no unnamed controls (3 runs on GitHub's Windows runner at 96 dpi, 2026-12-21, [PRODUCT.md](../../apps/file-organizer/PRODUCT.md#light-dark-and-high-contrast-2026-12-21)). Remaining: Narrator speech order, 150% and 200% scale, the other high contrast schemes, and the command bar's overflow menu in a narrow window. Fixed 2026-12-21: the confirm form opened scrolled past its title; it now opens with the title and all five values visible at 720 px, asserted by `themes.ps1` ([PRODUCT.md](../../apps/file-organizer/PRODUCT.md#confirm-form-opens-at-its-title-2026-12-21)).
- [ ] Every state (empty, running, partial, failed, finished) captured from the real build.
- [x] Original icon and package logos in `apps/file-organizer/assets` and `store/assets` ([assets README](../../apps/file-organizer/assets/README.md)); owner review of the icon still open.

## 5. Localization
- [x] UI resources for 31 locales with key, placeholder and direction tests ([PRODUCT.md](../../apps/file-organizer/PRODUCT.md#draft-locales-31-languages-2026-12-19--unreviewed-ai-drafts)). These are unreviewed AI drafts.
- [ ] Choose the launch locales (en-US plus the markets with search demand); human-review those and check RTL, CJK and long text in the real UI. Ship other drafts only once reviewed ([localization](../agents/localization.md)).

## 6. Store package and listing
- [ ] Owner completes Company Partner Center enrollment and verification ([STORE_ACCOUNT_SETUP](../STORE_ACCOUNT_SETUP.md)). This has the longest lead time; start it now.
- [ ] Reserve the name only when items 1 to 4 are nearly done; record identity values in `apps/file-organizer/store/identity.json`.
- [ ] Set manifest status `beta` and packaging `msix`; build the store flavor for x64 and ARM64.
- [ ] Windows App Certification Kit passes on the store package (the `msix-package.yml` workflow runs it; [RELEASE](../RELEASE.md)).
- [ ] Install, launch, update over the previous identity and uninstall on real x64 and ARM64 machines.
- [x] Store review request implemented for Store-signed installs with a persisted budget and 11 unit tests ([PRODUCT.md](../../apps/file-organizer/PRODUCT.md#store-review-request-2026-12-19)); still unverified in a Store-installed build.
- [ ] Listing: one primary search phrase per launch locale, description, screenshots from the shipping build, age rating, markets, privacy and support URLs; declare usage data collection (anonymous product usage, not linked to identity, not used for tracking) with the privacy policy `https://runlumi.app/windows/privacy/` ([telemetry](../agents/telemetry.md)) ([store-listing](../agents/store-listing.md)).

## 7. Website and launch
- [ ] Update the site entry, add the Store link and change the status guard in the same PR as the release ([website](../agents/website.md)).
- [ ] Submit through Partner Center with owner authorization; record submission ID, certification result and listing URL in the [release tracker](../STORE_RELEASE_TRACKER.md).
- [ ] After launch, follow the 90-day checkpoints in the [ROADMAP](../ROADMAP.md#first-90-days-and-checkpoint-decisions).
