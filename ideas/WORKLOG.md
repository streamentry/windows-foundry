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
