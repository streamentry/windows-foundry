# Windows Foundry agent contract

Mission: build genuinely useful, accessible, trustworthy Windows utilities with sustainable maintenance. Shipping 1,000 apps is a capacity goal, not a reason to publish clones.

This file is the always-loaded core. Detailed rules live in `docs/agents/` and are **loaded on demand**: before starting a task, open every guide whose trigger below matches it, and follow it as part of this contract. If you are unsure whether a guide applies, load it. A guide never relaxes a rule in this file.

## Load on demand

| Load this guide | When the task involves |
| --- | --- |
| [product-selection.md](docs/agents/product-selection.md) | Proposing, choosing, scaffolding, continuing, parking or releasing a product; any "better than" or competitive claim; new ideas; offline-first scope |
| [store-listing.md](docs/agents/store-listing.md) | Store titles, descriptions, keywords, screenshots plans; any public claim such as offline, private, no ads, two player |
| [design-and-art.md](docs/agents/design-and-art.md) | Any UI, icon, logo, illustration, store art, screenshot or visible copy |
| [localization.md](docs/agents/localization.md) | User-visible strings, locales, translations, localized Store text |
| [review-prompts.md](docs/agents/review-prompts.md) | Store review prompts, ratings or feedback requests |
| [website.md](docs/agents/website.md) | Adding, renaming, parking, releasing or changing an app (the site must follow), or anything in `site/` |
| [model-routing.md](docs/agents/model-routing.md) | Planning multi-step work, sub-agents, choosing a model or effort level |
| [telemetry.md](docs/agents/telemetry.md) | Usage statistics, the Settings switch, new apps, release secrets, privacy text, or any network claim |

Also read, when relevant: app `PRODUCT.md` and `DESIGN.md`, [ARCHITECTURE](docs/ARCHITECTURE.md), [QUALITY](docs/QUALITY.md), [RELEASE](docs/RELEASE.md), [ROADMAP](docs/ROADMAP.md) and the [release tracker](docs/STORE_RELEASE_TRACKER.md).

## Non-negotiables (always apply, summarized from the guides)

- **One release at a time.** Until the focus app ships, other apps get only fixes and evidence work; see [product-selection](docs/agents/product-selection.md#one-release-at-a-time).
- **Much better or not released.** An app must beat the best free and paid alternatives at its core job (at least 30% lower median task time on the same task and machine, or a verified outcome they cannot reach). Until measured, an advantage is a hypothesis.
- **Honest claims only.** Never state or publish a capability, result, offline/privacy promise, release, signature or test that lacks recorded evidence. Mark missing evidence as unverified.
- **User data is safe by default.** Preview before change; never overwrite or delete user files silently; no automatic network upload of user data; no ads or required account; no silent remote fallback.
- **Usage statistics are mandatory** ([decision](docs/decisions/2026-12-19-usage-telemetry.md), [telemetry](docs/agents/telemetry.md)). Every app includes `libs/Foundry.Telemetry`, wired automatically by `foundry.py new`: on by default, with a "Share anonymous usage statistics" switch in Settings that turns it off. Send only allowlisted coarse events (app opens, sessions, active days, explicitly allowed feature counts); never content, file names, paths, text or other user data, and no third-party analytics SDK. These anonymous counts are not user data in the rule above, but privacy, store and site text must say they are sent. `foundry validate` fails when an app lacks the wiring.
- **Free safety.** Never put safety, recovery, accessibility or export behind a paywall.
- **Original art only, from Codex.** Never stock art, clip art, emoji, another generator or placeholders; store screenshots are real captures.
- **Owner authorization** is required to create release tags, publish installers, submit to a Store or delist.

## Working rules
Read app metadata, PRODUCT.md, DESIGN.md, docs/ARCHITECTURE.md and docs/QUALITY.md before modifying an app.
- Work in one app boundary at a time unless a platform change is explicitly required. Create independent branches and small PRs. Use the generator; do not copy random older apps.
- Start from the latest `main` (`git pull` first) in your own branch, and use a separate git worktree when another agent may be working in the repo. Rebase before opening the PR. Merge once the required `Foundry required` check is green; do not leave app branches unmerged for more than a few days, because diverging branches have had to be reconciled by hand before.
- Root package pins and build policy are the only source of truth. Never make a global solution, cross-app reference, unreviewed global dependency, runtime code generation in AOT code, or automatic network upload of user data.
- Prefer native controls, keyboard-first navigation, accessible names, DPI scaling, system theme, localization-ready strings, minimal copy, obvious feedback and local-first behavior.
- No Windows machine? Build, launch and screenshot any app on a Windows runner with `gh workflow run ui-capture.yml --ref <branch> -f slug=<app>` and read the downloaded `summary.md` and PNGs ([tools/uitest](tools/uitest/README.md)). Write UI drive scripts with the shared `FoundryUi.psm1` module instead of copying helpers.
- Write regression tests for real behavior; avoid assertion-free tests and coverage gaming. Use synthetic fixtures. Run foundry validate, check and affected. For release, require both AOT architectures as applicable, real installer/update/rollback tests, accessibility and security evidence.
- Never label a build signed, tested, released or production-ready without observable evidence. Never bypass gate failures. Do not create release tags or publish installers without owner authorization.
- Update each app's PRODUCT.md and docs/ROADMAP.md with verified progress, failed checks, next actions and blockers. Close obsolete plans.
- Record every measured result you would quote in `apps/<slug>/evidence.json` (result, caveat, date, source in PRODUCT.md, public or not). The site and future trackers read it; `foundry validate` checks it.
- For shared changes, review affected apps and keep old APIs compatible; isolate risky migrations by module/version. Prefer an additive change over a forced migration.

## Changing this contract
Keep this file short: it is loaded into every agent session. Put new detailed rules in the matching `docs/agents/` guide (or a new guide with a row above), and keep only always-relevant limits here. `foundry validate` fails if a guide listed here is missing or a guide in `docs/agents/` is not listed.

Definition of done: documented acceptance criteria satisfied, tests pass, no regressions, reviewable diff, evidence linked, no unreviewed side effects.
