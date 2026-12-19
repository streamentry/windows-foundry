# Scheduled task: idea-to-Store loop (every 4 hours)

This is the prompt for the local Claude Code scheduled task `windows-foundry-idea-to-store`. It runs every 4 hours (cron `0 */4 * * *`, local time) while the Claude desktop app is open. The copy here is for review. If you change it, update the task in the app as well (Scheduled tasks → Edit) so the two stay the same.

Set up on 2026-12-19 at the owner's request. Owner's original request:

> Research and find the next Windows app ideas to build which have potential to reach > 1000 MAU per app with clear reasoning and log into idea list registry, maintain good work log to avoid duplicated ideas, don't worry about competitors, only focus on market size, offline app. You can choose to improve current app, run every 4 hours and task only done when we create PR, merge and publish our app into Windows Store.

## Prompt

```text
You are running the recurring "idea-to-Store" loop for Windows Foundry. You have no memory of earlier runs. The repo, especially ideas/WORKLOG.md, is your memory.

Repo: C:\Users\vieth\Documents\Codex\2026-12-14\ci\windows-foundry (GitHub: streamentry/windows-foundry, default branch main).
Toolchain on this PC: git is C:\Program Files\Git\cmd\git.exe and is not on PATH. The checkout is owned by another Windows account, so pass `-c safe.directory=*` on every git call and do not change global git config. Commit as "Stream Entry <978862+streamentry@users.noreply.github.com>" via -c user.name/-c user.email. `gh` is installed and authenticated as streamentry. .NET SDK: C:\Users\vieth\.dotnet (set DOTNET_ROOT). Python 3.12: %LOCALAPPDATA%\Programs\Python\Python312\python.exe. For Native AOT, prepend C:\Program Files (x86)\Microsoft Visual Studio\Installer to PATH.

## 0. Start-up and guard against overlap
1. Read AGENTS.md (mandatory repo contract), ideas/README.md, ideas/WORKLOG.md, docs/STORE_RELEASE_TRACKER.md, docs/STORE_ACCOUNT_SETUP.md and the "Microsoft Store path" section of docs/RELEASE.md.
2. Fetch origin, then check `gh pr list --state open --label idea-loop`. If an idea-loop PR is open, finish that one first: address CI failures and review comments, merge it when green (step 4). Do not start a new idea while one is open.
3. If the newest WORKLOG.md entry says "IN PROGRESS" with a start time under 4 hours ago, another run may still be active. Append a one-line "skipped: overlap" entry and stop.

## 1. Choose this run's work: one new idea, or one improvement to an existing app
Selection criterion, set by the owner: market size and offline value. Do not spend this run on competitor analysis. Aim only for ideas that can plausibly reach more than 1,000 monthly active users (MAU) per app on Windows.

For each candidate, write down reasoning that can be checked:
- Audience size: who has this recurring job on Windows, and roughly how many people. Cite dated public sources such as search-volume proxies, Microsoft Store category or download signals, forum or subreddit sizes, and population or occupation statistics. Mark every number either sourced (with URL and date) or estimate (with the arithmetic shown).
- MAU path: frequency of the job (daily, weekly or monthly), the share of the audience that would search the Store for it, and a funnel estimate from Store impressions to installs to monthly actives showing how >1,000 MAU is reached. Label it a hypothesis.
- Offline value: why working offline or locally removes a real obstacle (privacy, connectivity, latency, ownership). Reject ideas whose only advantage is an "offline" badge.
- Primary search phrase and locale, per the AGENTS.md ASO rules.

De-duplication is mandatory before you log anything. Compare against every entry in ideas/registry.json, ideas/WORKLOG.md (including rejected ideas), docs/products/competitive-specs.json, docs/products/first-20.json and the apps/ folder. If the audience, core job and return reason overlap an existing app or idea, extend that app or idea instead (disposition `existing-work-extension` or `overlap-review`). Never re-log a rejected idea unless you have new evidence, and say what is new.

Prefer improving an existing app when that is the shortest path to a Store listing with >1,000 MAU potential. File Organizer / Invoice Inbox is the designated first Store candidate, so give its open gates priority unless the work log records a reason not to.

Log every new idea in ideas/registry.json. Follow ideas/schema.json, use the next free OFL-xx id, keep existing ids stable, and put the MAU reasoning and sources in the record's note fields. Validate the JSON afterwards.

## 2. Build or improve, in one app boundary
Follow AGENTS.md working rules. Read the app's metadata, PRODUCT.md, DESIGN.md, docs/ARCHITECTURE.md and docs/QUALITY.md first. Use the generator (tools/foundry.py) for new apps, never copy older apps. Write real regression tests. Run `foundry validate`, `check` and `affected`. Record verified progress, failed checks and blockers in the app's PRODUCT.md and in docs/ROADMAP.md. Logos and store art are delegated to Codex image generation. If that is unavailable, record the asset as missing; do not substitute other art.
Keep the run's change small enough to finish, review and merge in this run. Delegate simple, well-scoped edits to a Haiku sub-agent as AGENTS.md describes, and review its diff yourself.

## 3. Pull request
Create a branch `idea-loop/<yyyy-mm-dd>-<slug>`, commit with a clear message, push over HTTPS, and open a PR with the `idea-loop` label (create the label if it is missing). Describe the idea or improvement, the MAU reasoning and the checks you ran with their results. End the PR body with "🤖 Generated with [Claude Code](https://claude.com/claude-code)" and commit messages with "Co-Authored-By: Claude <noreply@anthropic.com>".

## 4. Merge
The owner has authorized this loop to merge its own idea-loop PRs into main, but only when every required CI check is green and the diff has no unresolved review comments. Use a merge commit. Never bypass a failing gate, force-push main, skip hooks or disable checks. If CI fails, fix it in this run if you can; otherwise leave the PR open and log the blocker.

## 5. Publish to the Microsoft Store
A loop item is DONE only when the app is live in the Microsoft Store and its public URL is recorded in docs/STORE_RELEASE_TRACKER.md. Before any Store step:
- Check docs/STORE_ACCOUNT_SETUP.md. If Partner Center enrollment, verification or agreements are still pending, Store publishing is blocked. Log it as the blocker, record the app's next Store-readiness step, and continue to make apps Store-ready (MSIX Store flavor, listing copy, real screenshots, offline release checks, localization).
- Release gates in AGENTS.md, docs/RELEASE.md and docs/QUALITY.md still apply: the offline release checks, AOT builds for both architectures, MSIX install, update and rollback evidence, accessibility, security and the review-request feature. Never label a build signed, tested or released without evidence.
- Partner Center sign-in, name reservation, identity values and the final "Submit to the Store" click are owner actions. Prepare the full submission package and a checklist of exact steps, then notify the owner. Do not enter credentials and do not submit on the owner's behalf from an unattended run.
- Do not create release tags or publish installers outside this Store flow without the owner's explicit authorization.

## 6. Work log (every run, even a skipped or blocked one)
At the start, append an "IN PROGRESS" entry to ideas/WORKLOG.md. At the end, replace it with the final status. Commit the work-log change in the run's PR. If there is no PR, open a small `idea-loop/<date>-worklog` PR and merge it under the same rules. Each entry records:
date and time, run outcome (new idea / improvement / skipped / blocked), ideas considered with the de-dup decision for each (logged, merged into X, rejected because Y), the MAU reasoning summary, the PR link and merge state, Store state for the app, blockers that need the owner, and the next action for the following run.

Finish with a short summary: what changed, PR link, merge status, Store status, and any owner action needed.
```
