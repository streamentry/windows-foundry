# Idea-to-Store loop work log

Append-only log for the scheduled loop described in [docs/automation/idea-to-store-loop.md](../docs/automation/idea-to-store-loop.md). Each run reads this log first to avoid duplicating ideas and work. Rejected ideas stay listed with their reason so later runs do not propose them again without new evidence.

Entry format:

```
## <yyyy-mm-dd hh:mm> — <outcome: new idea | improvement | skipped | blocked> — <STATUS: IN PROGRESS | DONE | BLOCKED>
- Ideas considered: <id/slug> — <logged | merged into X | rejected: reason>
- MAU reasoning: <audience size (sourced/estimate) → frequency → funnel → MAU>
- PR: <link> — <open | merged | blocked>
- Store: <app slug> — <state>
- Owner action needed: <none | ...>
- Next run: <action>
```

## 2026-12-19 — setup — DONE
- Loop created at the owner's request; runs every 4 hours from the Claude desktop app.
- Known blocker at setup: Partner Center Company account enrollment, verification and agreements are pending (see docs/STORE_ACCOUNT_SETUP.md). Store publishing can't complete until the owner finishes them. 0/19 apps published.
- Next run: review the registry (OFL-01…) and existing apps for the >1,000 MAU candidates, starting with File Organizer / Invoice Inbox Store readiness.

## 2026-12-19 15:14 — new idea — DONE
- Overlap guard: no open idea-loop PR; no IN PROGRESS entry. But the main checkout had uncommitted File Organizer edits made at 15:10, four minutes before this run (StoreReview.cs, ReviewBudget.cs with tests, 30 new locale folders, MainWindow review-request wiring). Another session is working on Invoice Inbox's review-request and localization gates, so this run left that checkout and app untouched and worked in a separate worktree.
- Ideas considered:
  - File Organizer / Invoice Inbox gates — deferred this run: actively being changed by another session (see above). Not a de-dup decision.
  - OFL-11 offline-budget-from-bank-exports — logged as `new-candidate`. De-dup: no app, brief or registry idea covers household budgeting. Nearest are OFL-08 (large CSV/Parquet cleaning for analysts: different buyer and job, shares CSV parsing only) and file-organizer (business invoices for bookkeepers). Not previously rejected.
- MAU reasoning (hypothesis):
  - Audience, sourced: Mint had 3.6M monthly active users in 2021 ([Engadget, 2023-11-02](https://www.engadget.com/intuit-is-closing-down-mint-its-popular-free-budget-tracking-app-054145229.html); [Bloomberg, 2023-11-01](https://www.bloomberg.com/news/articles/2023-11-01/intuit-winds-down-personal-finance-app-mint-shifts-users-to-credit-karma)) and Credit Karma, its replacement, lacks monthly category budgets (Engadget). Microsoft's own Money in Excel stopped connecting accounts on 2023-06-30 ([Microsoft FAQ](https://support.microsoft.com/en-us/excel/end-of-support-for-money-in-excel-faq), checked 2026-12-19). r/personalfinance has ~21–22M members (third-party trackers, 2025, e.g. [GummySearch](https://gummysearch.com/tools/subreddit-finder/financial-independence); approximate). YNAB, the leading paid alternative, costs $109/year (secondary sources, checked 2026-12-19; ynab.com not loaded).
  - Estimate: even if only 5% of the 3.6M former Mint MAU budget on a Windows PC and dislike both subscriptions and bank-login sharing, that is ~180k people; >1,000 MAU needs ~0.6% of them.
  - Frequency: monthly import and reconcile, with weekly glances; a monthly job counts toward MAU.
  - Funnel hypothesis: ~20k monthly Store impressions on "budget"/"personal finance" queries × 5% install rate = 1,000 installs/month × 30% still active the next month ≈ 300 retained per month → >1,000 MAU after ~4 months if retention holds. Store impressions are unknown until Partner Center access; record Store search observations first.
- Offline value: privacy (no bank credentials to an aggregator), ownership (local file survives service shutdowns like Mint and Money in Excel), no subscription.
- Primary search phrase: "offline budget app" (en-US); supporting: "no subscription", "private". Hypothesis only.
- Registry note: ideas/schema.json has no per-record note field and caps `source_order` at 20 (from the founder's list). OFL-11 uses `source_order` 11 and points `related_work` to this entry for its MAU reasoning. Changing the shared cross-Foundry schema is left for the owner.
- PR: see below — opened by this run.
- Store: no app changed. Publishing remains blocked portfolio-wide by Partner Center Company enrollment (0/19 published).
- Owner action needed: (1) finish Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md); (2) commit or discard the uncommitted File Organizer work in the main checkout so the loop can pick up Invoice Inbox gates without colliding; (3) optionally decide whether the idea schema should gain a `note` field for MAU sources.
- Next run: if the File Organizer working tree is clean, take one open Invoice Inbox Store-readiness gate (Store MSIX flavor or offline release checks). Otherwise run OFL-11's next_test (Store search observations for "budget" in en-US and de-DE) and record the results.

## 2026-12-19 ~19:00 — improvement — DONE (PR below; merge state recorded in the PR)
- Overlap guard: no open idea-loop PR, no IN PROGRESS entry. The main checkout's local `main` was 16 commits behind origin and its `origin` remote uses SSH (fetch failed); this run fetched over HTTPS and worked in a separate worktree from origin/main 47f400f. The File Organizer working tree is now clean (#45 merged the earlier uncommitted work).
- Ideas considered:
  - Invoice Inbox (`file-organizer`) release checklist item 2.3 (junction, permission-denied, disk-full, cloud-placeholder) — taken this run, per the one-release-at-a-time focus rule and the last run's next action. Extension of existing work; no new registry record.
  - OFL-11 offline budget — not advanced: the focus rule (docs/agents/product-selection.md) allows only fixes and evidence work on non-focus items until Invoice Inbox ships. No new evidence; registry unchanged.
  - No new ideas logged.
- MAU reasoning: unchanged from the Invoice Inbox brief (docs/products/briefs/05-file-organizer.md); this run adds data-safety evidence, which gates any Store listing, rather than new demand evidence. Still a hypothesis.
- Work: 10 real-NTFS regression tests (`NtfsEdgeCaseTests`): junctioned category folder (at preview and appearing after preview), folder chosen through a junction, unreadable source, source that cannot be renamed, source held open by another app, category folder that denies file creation, undo blocked by permissions and by an open file, read-only file round trip. All pass locally; results in apps/file-organizer/PRODUCT.md. Two first-draft assertions were wrong about NTFS or the design (deny-Delete on a file alone does not block a rename when the folder grants Delete-child; a batch's `finished` marker means apply completed, not undo) and were corrected; no app code change was needed.
- Store: `file-organizer` — not submitted. Still prototype; checklist items 1 (user study, benchmark), 2.2 (real process kill), 2.3 remainder (disk full, cloud placeholders), 3 (offline and traffic checks), 4, 6 open.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still the longest lead-time blocker; (2) optional: the main checkout's `origin` uses SSH, which fails from this account; switching it to HTTPS or updating local `main` is the owner's call.
- Next run: Invoice Inbox item 2.3 remainder — a cloud-placeholder test (file with the Offline/RecallOnDataAccess attribute is skipped at preview and refused at move) and a disk-full test on a small VHD or a quota-limited folder if it can run unprivileged; otherwise item 2.2, a real process-kill harness at each journal boundary.

## 2026-12-19 18:10 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE. Local `main` was behind origin (SSH remote still fails from this account); fetched over HTTPS and fast-forwarded to a926ac6 before branching.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) release checklist item 2.3, cloud placeholders — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Invoice Inbox item 2.3 disk full — not taken: needs a small VHD or quota volume, which needs admin rights an unattended run should not use.
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). Data safety with OneDrive folders gates any Store listing: many Windows users keep Documents/Desktop in OneDrive, so an inbox there is a common case, not an edge case. Hypothesis.
- PR: https://github.com/streamentry/windows-foundry/pull/53 — merged by this run once `Foundry required` was green (merge commit).
- Work: found and fixed a real bug — files whose content is not on this PC (Offline / RECALL_ON_OPEN / RECALL_ON_DATA_ACCESS) were previewed, hashed and moved, which downloads them or fails offline. One shared check now covers preview, move, undo, filing plan, reconciliation and intake. 13 new `CloudPlaceholderTests`; 4 behaviour tests fail without the fix. No new UI strings (reuses an existing, localized message).
- Store: `file-organizer` — not submitted, still prototype. Open: item 1 (user study, benchmark), 2.2 (real process kill), 2.3 (disk full, real OneDrive placeholder), 3 (offline and traffic checks), 4, 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional: a one-off check in a real OneDrive folder (make a file online-only, run Preview) to close the placeholder half of 2.3; (3) optional: switch the main checkout's `origin` to HTTPS.
- Next run: item 2.2 — a real process-kill harness (child process killed at each journal boundary, then recovery from a fresh process), since disk full needs admin.

## 2026-12-19 20:30 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE. The main checkout's `origin` still uses SSH (fetch fails); fetched over HTTPS and worked in a separate worktree from origin/main c72bdcb.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) release checklist item 2.2, process kill at each journal boundary — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Invoice Inbox item 2.3 disk full — not taken: still needs a small VHD or quota volume (admin rights).
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). Crash safety of the move journal gates any Store listing; it adds safety evidence, not demand evidence. Hypothesis.
- Work: test-only child process `tests/FileOrganizer.KillHarness` runs the real journal and pauses at every boundary; 10 new `ProcessKillTests` kill it with TerminateProcess after each intent write, each move (including before the `finished` marker) and each restore, then recover from the test process. All 59 Windows tests pass locally; removing the intent write fails 9 of the 10 new tests. No app code change needed; no bug found.
- PR: https://github.com/streamentry/windows-foundry/pull/55 — merged by this run once `Foundry required` is green (merge commit); if this line is on main, the merge happened.
- Store: `file-organizer` — not submitted, still prototype. Item 2.2 stays open for the installed app killed mid-batch. Open: item 1 (user study, benchmark), 2.1 (release-commit CI on both AOT architectures), 2.2 (installed-app kill), 2.3 (disk full, real OneDrive placeholder), 3, 4, 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional: kill the installed app from Task Manager during a filing batch, reopen, run recovery, and note the result (closes 2.2); (3) optional: a real OneDrive online-only file check (2.3); (4) optional: switch the main checkout's `origin` to HTTPS.
- Next run: item 2.2 remainder if it can be automated unattended — a UIA drive of the built app (FoundryUi.psm1) that starts a large filing batch, kills the app process mid-batch, relaunches and runs recovery; otherwise item 3, the offline release checks script.

## 2026-12-20 04:00 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE. The main checkout is on `site/i18n-batch1` with uncommitted site/i18n changes (another session's work) and its `origin` still uses SSH; this run fetched over HTTPS and worked in a separate worktree from origin/main 2e0a06c, leaving that checkout untouched.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) release checklist item 2.2 remainder, the real app killed mid-batch — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Invoice Inbox item 2.3 disk full — not taken: still needs a small VHD or quota volume (admin rights).
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). Crash safety of the real app gates any Store listing; this adds safety evidence, not demand evidence. Hypothesis.
- Work: `apps/file-organizer/tests/ui/kill-mid-batch.ps1` drives the published x64 Native AOT exe through UI Automation: kill mid-move, relaunch, check the interrupted batch offers exactly the filed files, kill mid-undo, relaunch, finish the undo, then a full batch and undo. Every file checked by path and SHA-256 after each step. 3 of 3 runs pass (1,500 and 2 × 3,000 files); a mutant build without the intent write fails at step 2. No app code change; no bug found. evidence.json gains `app-killed-mid-batch` (not public).
- Store: `file-organizer` — not submitted, still prototype. Item 2.2 now open only for an installed package (MSIX or Velopack), ARM64 and a kill during invoice filing. Open: item 1 (user study, benchmark), 2.1, 2.2 remainder, 2.3 (disk full, real OneDrive placeholder), 3, 4, 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional: a real OneDrive online-only file check (2.3); (3) optional: switch the main checkout's `origin` to HTTPS.
- Next run: item 3, offline release checks — a script that runs the published exe with outbound traffic blocked for its process only (a Windows Firewall rule needs admin, so first check whether an unprivileged method exists; otherwise record it as an owner step) through launch, preview, move and undo; or extend `kill-mid-batch.ps1` to kill during invoice filing (Filed\YYYY-MM).

## 2026-12-20 08:10 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE (PR #58 merged). The main checkout is still on `site/i18n-batch1` with uncommitted site changes (another session's work) and its `origin` still uses SSH; this run fetched over HTTPS and worked in a separate worktree from origin/main dbb20fc.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) release checklist item 3, outbound traffic during launch, use and recovery — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Item 3.1, networking blocked before launch — not taken: blocking one process's outbound traffic needs a firewall rule (admin). Recorded as an owner step.
  - Kill during invoice filing (item 2.2 remainder) — not taken this run; still open.
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). A no-unexpected-traffic result is required before any offline or privacy claim in the listing; it adds trust evidence, not demand evidence. Hypothesis.
- Work: `apps/file-organizer/tests/ui/outbound-traffic.ps1` drives the published x64 Native AOT exe (built without telemetry values) through invoice filing, both CSV exports, undo, restart and idle, and records every TCP/UDP socket the app owns from the IP Helper tables (no admin). 4 of 4 runs: no socket. Positive control in every run; a control build with telemetry pointed at 192.0.2.1 is caught (4 SYN_SENT, one per launch) and passes only with `-AllowRemote 192.0.2.1`. No app code change; no bug found. evidence.json gains `no-traffic-without-telemetry` (not public).
- PR: https://github.com/streamentry/windows-foundry/pull/59 — merged by this run once `Foundry required` is green (merge commit); if this line is on main, the merge happened.
- Store: `file-organizer` — not submitted, still prototype. Open: item 1 (user study, benchmark), 2.1, 2.2 remainder, 2.3 (disk full, real OneDrive placeholder), 3 (networking blocked; release candidate with telemetry endpoint allowed; installed package; ARM64), 4, 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional, needs admin: block outbound traffic for the app (Windows Firewall rule), run the full flow, and note the result (item 3.1); (3) optional: a real OneDrive online-only file check (2.3); (4) optional: switch the main checkout's `origin` to HTTPS.
- Next run: extend `kill-mid-batch.ps1` to kill during invoice filing (Filed\YYYY-MM renaming, item 2.2 remainder), or item 4, a keyboard-only and Narrator-order check of the core task through UI Automation.

## 2026-12-20 12:11 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE (PR #59 merged). The main checkout is still on `site/i18n-batch1` with uncommitted site changes (another session's work) and its `origin` still uses SSH; this run fetched over HTTPS and worked in a separate worktree from origin/main 2472d7c, leaving that checkout untouched.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) release checklist item 2.2 remainder, a kill during invoice filing — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Item 4, keyboard-only and Narrator-order check — not taken this run; next.
  - Item 2.3 disk full and item 3.1 networking blocked — not taken: both need admin rights (VHD or quota volume; firewall rule).
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). Crash safety of invoice filing, the app's core monthly job, gates any Store listing; this adds safety evidence, not demand evidence. Hypothesis.
- Work: `apps/file-organizer/tests/ui/kill-mid-filing.ps1` drives the published x64 Native AOT exe through UI Automation: confirm 250 invoices, file them into `Filed\2026-11`, kill mid-filing, relaunch, check the interrupted batch offers exactly the filed invoices, kill mid-undo, relaunch, finish the undo, then a full filing and undo. Every invoice checked at its original or filed path by SHA-256 after each step. 3 of 3 runs pass; a mutant build without the intent write fails at step 2 (122 filed, 0 offered). No app code change; no bug found. A 400-invoice first draft failed because one invoice batch reads at most 300 documents (by design); the script now refuses more than 300. evidence.json gains `app-killed-mid-invoice-filing` (not public). Checks: `foundry validate` (19 apps), `foundry check file-organizer` (all tests pass, 59 Windows tests).
- Store: `file-organizer` — not submitted, still prototype. Item 2.2 now open only for an installed package (MSIX or Velopack) and ARM64. Open: item 1 (user study, benchmark), 2.1, 2.2 remainder, 2.3 (disk full, real OneDrive placeholder), 3, 4, 5 (launch locales), 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional, needs admin: networking-blocked run (item 3.1) and a disk-full run (item 2.3); (3) optional: a real OneDrive online-only file check (2.3); (4) optional: switch the main checkout's `origin` to HTTPS.
- Next run: item 4 — a keyboard-only drive of the core invoice task (Tab/Enter/Space through UI Automation focus, no mouse patterns) that records the focus order and checks every focused control has an accessible name; or item 2.2 on an installed test-flavor MSIX (`foundry.py msix --flavor test`, signed with `tools/msix-test-cert.ps1`) if that can install without admin.

## 2026-12-20 16:10 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE (PR #60 merged, 12:11). The main checkout is still on `site/i18n-batch1` with uncommitted site changes (another session's work) and its `origin` still uses SSH; this run fetched over HTTPS and worked in a separate worktree from origin/main 76e343f, leaving that checkout untouched.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) release checklist item 4, keyboard-only core task — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Item 2.2 on an installed test-flavor MSIX — not taken this run; installing a test-signed package needs its certificate trusted (admin), still to confirm.
  - Item 2.3 disk full and item 3.1 networking blocked — not taken: both need admin rights.
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). Bookkeepers confirm invoices in bulk, often from the keyboard; a broken Enter path lowers retention on the core monthly task and blocks the accessibility gate. Hypothesis.
- Work: `apps/file-organizer/tests/ui/keyboard-only.ps1` drives the published x64 Native AOT exe with real key presses only (new shared `Send-FoundryKey`, `Send-FoundryText`, `Get-FoundryFocus` in `tools/uitest/FoundryUi.psm1`). It found two real defects, now fixed in `MainWindow.xaml.cs`: after Invoice review focus jumped to Settings, so Enter opened Settings instead of confirming; and Enter inside a form field did nothing. 3 of 3 runs pass on the fixed build; the pre-fix build fails at the focus check; a build with only the first fix fails at confirming invoice 2. evidence.json gains `keyboard-only-core-task` (not public). Not fixed, recorded: 13 Tabs from the list to Undo batches after filing, and focus jumps to Settings after an undo.
- PR: https://github.com/streamentry/windows-foundry/pull/63 — merged by this run once `Foundry required` is green (merge commit); if this line is on main, the merge happened.
- Found while running unattended: the drive needs an idle, unlocked desktop. The owner's desktop became active mid-run, and the script waited without sending keys until it was idle again, as designed.
- Store: `file-organizer` — not submitted, still prototype. Open: item 1 (user study, benchmark), 2.1, 2.2 remainder, 2.3, 3, 4 (Narrator, high contrast, dark, 150/200%), 5 (launch locales), 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional, about 10 minutes: run the core task with Narrator on (Win+Ctrl+Enter) and note anything read out of order or not announced (item 4); (3) optional, needs admin: the networking-blocked (3.1) and disk-full (2.3) runs; (4) optional: switch the main checkout's `origin` to HTTPS.
- Next run: fix focus after filing and after undo (return focus to the next useful command), extending `keyboard-only.ps1` to assert it; or item 4's dark theme and high-contrast captures through `Set-FoundryAppTheme` plus the 150% DPI check.

## 2026-12-20 20:11 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE (PR #63 merged, 16:10). The main checkout is still on `site/i18n-batch1` with uncommitted site changes (another session's work) and its `origin` still uses SSH; this run fetched over HTTPS and worked in a separate worktree from origin/main d47721f, leaving that checkout untouched.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) release checklist item 4, focus after launch, filing and undo — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Item 4 dark theme, high contrast and 150% captures — not taken this run; next candidate.
  - Item 2.2 on an installed test-flavor MSIX, item 2.3 disk full and item 3.1 networking blocked — not taken: each needs admin rights (trusting a test certificate, a VHD or quota volume, a firewall rule).
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). Bookkeepers file and hand off invoices monthly, often from the keyboard; landing on Save handoff after filing removes 13 Tabs from the core monthly task, and the accessibility gate blocks any Store listing. Hypothesis.
- Work: `MainWindow.xaml.cs` gains one focus helper, `FocusWhenReady`, which waits for dialogs and flyouts to close and checks that focus holds. Focus now starts on Folder at launch, goes to Save handoff after filing, back to File invoices after a cancelled filing dialog, and back to Undo batches after an undo. `keyboard-only.ps1` asserts all four. 3 of 3 runs pass on the published x64 Native AOT build; the pre-fix build fails at the launch check. The drive also caught a mistake in the first draft: the focus call sat after `finally`, so the cancel path's `return` skipped it. evidence.json gains `keyboard-focus-after-launch-filing-undo` (not public). Checks: `foundry validate` (19 apps), `foundry check file-organizer` (155 core and 59 Windows tests pass).
- PR: see the PR that adds this entry (branch `idea-loop/2026-12-20-invoice-inbox-focus-after-batch`) — merged by this run once `Foundry required` is green (merge commit); if this line is on main, the merge happened.
- Store: `file-organizer` — not submitted, still prototype. Open: item 1 (user study, benchmark), 2.1, 2.2 remainder, 2.3, 3, 4 (Narrator, high contrast, dark, 150/200%, focus after Preview, Move, Export and Save handoff), 5 (launch locales), 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional, about 10 minutes: run the core task with Narrator on (Win+Ctrl+Enter) and note anything read out of order or not announced (item 4); (3) optional, needs admin: the networking-blocked (3.1) and disk-full (2.3) runs; (4) optional: switch the main checkout's `origin` to HTTPS.
- Next run: item 4's dark theme and high-contrast captures through `Set-FoundryAppTheme` plus the 150% DPI check; or extend `FocusWhenReady` to Preview, Move, Export and Save handoff with matching drive steps.

## 2026-12-21 00:11 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE (PR #64 merged). The main checkout is still on `site/i18n-batch1` with uncommitted site changes (another session's work) and its `origin` still uses SSH; this run fetched over HTTPS and worked in a separate worktree from origin/main b8c7941, leaving that checkout untouched.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) release checklist item 4, focus after Preview, Move, Export and Save handoff — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Item 4 dark theme, high contrast and 150% captures — not taken this run; still open.
  - Item 2.2 on an installed test-flavor MSIX, item 2.3 disk full and item 3.1 networking blocked — not taken: each needs admin rights.
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). Monthly filing, handoff and export are the core repeat tasks; focus that falls to Settings after each one costs keyboard users every month, and the accessibility gate blocks any Store listing. Hypothesis.
- Work: `MainWindow.xaml.cs` calls `FocusWhenReady` after Preview (to Move), Move (to Undo batches; Move again on cancel), Save handoff and Reconciliation CSV (back to the pressed button, saved or cancelled). `keyboard-only.ps1` gains step 4b (both CSV dialogs: Escape, then save to a path outside the inbox) and step 7 (Preview, Move with Escape and for real, undo), plus `-Maximize`, on by default under GitHub Actions.
- Verification: the local desktop was locked (LogonUI running), so the drive refused to send keys locally (2 attempts, as designed). It ran on GitHub's Windows runner through `ui-capture.yml` instead: 3 of 4 runs pass; one failed inside the Save handoff dialog (Save not reached within 6 Tabs). In every passing run Save is 4 Tabs from the path box in that dialog but 1 in the identical Export dialog — an open finding, recorded in PRODUCT.md; the drive now names the Tab stops on such a failure. A control branch with the pre-fix `MainWindow.xaml.cs` fails at the first new check (focus on an invoice row after Escape on Save handoff); the branch was deleted afterwards. `foundry validate` (19 apps), `foundry check file-organizer` (155 core and 59 Windows tests pass), `tools/tests` OK; the x64 Native AOT publish builds and passes its launch check. evidence.json gains `keyboard-focus-after-preview-move-export-handoff` (not public).
- PR: see the PR that adds this entry (branch `idea-loop/2026-12-21-invoice-inbox-focus-commands`) — merged by this run once `Foundry required` is green (merge commit); if this line is on main, the merge happened.
- Store: `file-organizer` — not submitted, still prototype. Open: item 1 (user study, benchmark), 2.1, 2.2 remainder, 2.3, 3, 4 (Narrator, high contrast, dark, 150/200%, overflow menu, the Save handoff dialog's extra Tab stops), 5 (launch locales), 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional, about 10 minutes: Narrator run of the core task (item 4); (3) optional, needs admin: networking-blocked (3.1) and disk-full (2.3) runs; (4) optional: switch the main checkout's `origin` to HTTPS.
- Next run: identify the Save handoff dialog's extra Tab stops (run the drive on CI; it now names them) and fix them if focus leaves the dialog; or item 4's dark theme and high-contrast captures through `Set-FoundryAppTheme`.

## 2026-12-21 04:11 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE (PR #67 merged, 00:11). The main checkout is still on `site/i18n-batch1` with uncommitted site changes (another session's work) and its `origin` still uses SSH; this run fetched over HTTPS and worked in a separate worktree (`wf-loop-1221b`) from origin/main 4b2b470, leaving that checkout untouched.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) item 4, the Save handoff dialog's extra Tab stops — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Item 4 dark theme, high contrast and 150% captures — not taken this run; next candidate.
  - Item 2.2 on an installed test-flavor MSIX, item 2.3 disk full and item 3.1 networking blocked — not taken: each needs admin rights.
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). An open "focus may leave the dialog" finding blocked the accessibility gate on the monthly handoff step; closing it with evidence adds trust evidence, not demand evidence. Hypothesis.
- Work: logged every Tab stop in both CSV dialogs on CI. The 3 extra stops were the path box itself: Tabs were sent before the typed path arrived (581 to 887 ms for the first long path; the helper waits 150 ms), so the queued Tabs cycled path box, Save, Cancel and ended on Save. Not an app defect; no app code change. `keyboard-only.ps1` now waits until the box holds the typed path (`Wait-Typed`) and requires Save to be exactly 1 Tab away in both dialogs. 4 of 4 runs on GitHub's Windows runner pass (runs 50680929108, 50681207927, 50681510614, 50681833573); the run before the wait (50680561879) logged path box ×3 then Save. evidence.json gains `keyboard-save-dialogs-tab-order` (not public). Local desktop locked (LogonUI running), so the drive did not run locally. Checks: `foundry validate` (19 apps), `tools/tests` OK, `foundry check file-organizer` (155 core and 59 Windows tests pass).
- PR: see the PR that adds this entry (branch `idea-loop/2026-12-21-invoice-inbox-handoff-tabs`) — merged by this run once `Foundry required` is green (merge commit); if this line is on main, the merge happened.
- Store: `file-organizer` — not submitted, still prototype. Open: item 1 (user study, benchmark), 2.1, 2.2 remainder, 2.3, 3, 4 (Narrator, high contrast, dark, 150/200%, overflow menu), 5 (launch locales), 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional, about 10 minutes: Narrator run of the core task (item 4); (3) optional, needs admin: networking-blocked (3.1) and disk-full (2.3) runs; (4) optional: switch the main checkout's `origin` to HTTPS.
- Next run: item 4's dark theme and high-contrast captures through `Set-FoundryAppTheme` plus a 150% scale check on CI; or drive the overflow menu in a narrow window (Save handoff fallback order).

## 2026-12-21 08:11 (local) — improvement — DONE (PR and merge state below)
- Overlap guard: no open idea-loop PR, newest entry DONE (PR #68 merged, 04:11). The main checkout is still on `site/i18n-batch1` with uncommitted site changes (another session's work) and its `origin` still uses SSH; this run fetched over HTTPS and worked in a separate worktree (`wf-loop-1221c`) from origin/main 356fd2c, leaving that checkout untouched.
- Ideas considered:
  - Invoice Inbox (`file-organizer`) item 4, dark theme and high contrast — taken (last run's next action; focus app). Extension of existing work; no registry record.
  - Item 4, 150% and 200% scale — not taken: the runner's display is fixed at 96 dpi, and changing scale needs a sign-out or an undocumented API. Still open.
  - Item 2.2 on an installed test-flavor MSIX, item 2.3 disk full and item 3.1 networking blocked — not taken: each needs admin rights.
  - OFL-11 offline budget — not advanced (one-release-at-a-time rule); no new evidence. No new ideas logged.
- MAU reasoning: unchanged (docs/products/briefs/05-file-organizer.md). High contrast and dark theme are part of the accessibility gate that blocks any Store listing; this adds trust evidence, not demand evidence. Hypothesis.
- Work: `apps/file-organizer/tests/ui/themes.ps1` (test only, no app change) opens the published app with invoices read in Light, Dark and Windows high contrast and checks the real window image: it must follow the app theme, use only system colors in high contrast (blend rule plus a filled-area rule), and have no unnamed controls. 3 of 3 runs pass on GitHub's Windows runner (50707700794, 50708110784, 50708608133; the last with the final script). A control branch adding one fixed tint fails Dark and high contrast (50708611166); the blend-only first draft had let that tint pass in high contrast, so the filled-area rule was added. Control branch deleted. Found, not fixed: the confirm form opens scrolled past its title. evidence.json gains `light-dark-high-contrast` (not public). Local desktop locked (LogonUI running), so nothing ran locally. Checks: `foundry validate` (19 apps), `tools/tests` (42 OK), `foundry check file-organizer` (155 core and 59 Windows tests pass).
- PR: see the PR that adds this entry (branch `idea-loop/2026-12-21-invoice-inbox-themes`) — merged by this run once `Foundry required` is green (merge commit); if this line is on main, the merge happened.
- Store: `file-organizer` — not submitted, still prototype. Open: item 1 (user study, benchmark), 2.1, 2.2 remainder, 2.3, 3, 4 (Narrator, 150/200%, other high contrast schemes, overflow menu, confirm form scroll), 5 (launch locales), 6.
- Owner action needed: (1) Partner Center Company enrollment, verification and agreements (docs/STORE_ACCOUNT_SETUP.md) — still blocks all publishing; (2) optional, about 10 minutes: Narrator run of the core task (item 4); (3) optional, needs admin: networking-blocked (3.1) and disk-full (2.3) runs; (4) optional: switch the main checkout's `origin` to HTTPS.
- Next run: fix the confirm form opening scrolled past its title (scroll the panel to the top when it opens, then focus the field) and assert the title is on screen in `themes.ps1`; or drive the overflow menu in a narrow window.
