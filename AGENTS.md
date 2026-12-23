# Windows Foundry agent contract

Read the [Binary Fortress strategy](strategy.md) and [250-app research queue](ideas/top-250.md) before portfolio decisions. Follow [product selection](docs/agents/product-selection.md) for active work.

**First priority: make all 250 apps in [ideas/top-250.md](ideas/top-250.md) ready for Microsoft Store review**, in rank order, starting with Invoice Inbox. See [Store-review ready](docs/agents/product-selection.md#first-priority-250-apps-ready-for-store-review) for what counts as done.

Mission: build genuinely useful, accessible, trustworthy Windows utilities with sustainable maintenance. Shipping 1,000 apps is a capacity goal, not a reason to publish clones.

This file is the always-loaded core. Detailed rules live in `docs/agents/` and are **loaded on demand**: before starting a task, open every guide whose trigger below matches it, and follow it as part of this contract. If you are unsure whether a guide applies, load it. A guide never relaxes a rule in this file.

## Load on demand

| Load this guide | When the task involves |
| --- | --- |
| [product-selection.md](docs/agents/product-selection.md) | Proposing, choosing, scaffolding, continuing, parking or releasing a product; any "better than" or competitive claim; new ideas; offline-first scope |
| [store-listing.md](docs/agents/store-listing.md) | Store titles, descriptions, keywords, screenshots plans; any public claim such as offline, private, no ads, two player |
| [store-submission.md](docs/agents/store-submission.md) | Reserving a Store name, building Store packages, filling in or submitting anything in Partner Center, certification results |
| [design-and-art.md](docs/agents/design-and-art.md) | Any UI, icon, logo, illustration, store art, screenshot or visible copy |
| [localization.md](docs/agents/localization.md) | User-visible strings, locales, translations, localized Store text |
| [review-prompts.md](docs/agents/review-prompts.md) | Store review prompts, ratings or feedback requests |
| [website.md](docs/agents/website.md) | Adding, renaming, parking, releasing or changing an app (the site must follow), or anything in `site/` |
| [model-routing.md](docs/agents/model-routing.md) | Planning multi-step work, sub-agents, choosing a model or effort level |
| [telemetry.md](docs/agents/telemetry.md) | Usage statistics, the Settings switch, new apps, release secrets, privacy text, or any network claim |

Also read, when relevant: app `PRODUCT.md` and `DESIGN.md`, [ARCHITECTURE](docs/ARCHITECTURE.md), [QUALITY](docs/QUALITY.md), [RELEASE](docs/RELEASE.md), [ROADMAP](docs/ROADMAP.md) and the [release tracker](docs/STORE_RELEASE_TRACKER.md).

## Non-negotiables (always apply, summarized from the guides)

- **250 apps Store-review ready first.** Work the [top-250 list](ideas/top-250.md) in rank order until each app is ready for Store review; see [product-selection](docs/agents/product-selection.md#first-priority-250-apps-ready-for-store-review). Ready for review is not submitted: submission still needs owner authorization.
- **Much better or not released.** An app must beat the best free and paid alternatives at its core job (at least 30% lower median task time on the same task and machine, or a verified outcome they cannot reach). Until measured, an advantage is a hypothesis.
- **Honest claims only.** Never state or publish a capability, result, offline/privacy promise, release, signature or test that lacks recorded evidence. Mark missing evidence as unverified.
- **User data is safe by default.** Preview before change; never overwrite or delete user files silently; no automatic network upload of user data; no ads or required account; no silent remote fallback.
- **Usage statistics are mandatory** ([decision](docs/decisions/2026-12-19-usage-telemetry.md), [telemetry](docs/agents/telemetry.md)). Every app sends only allowlisted anonymous counts to our own service, never content, file names, paths or text, and no third-party analytics SDK. Privacy, store and site text must say they are sent. Setup rules: [Telemetry: how to set it up the right way](#telemetry-how-to-set-it-up-the-right-way).
- **Free safety.** Never put safety, recovery, accessibility or export behind a paywall.
- **Original art only, from Codex.** Never stock art, clip art, emoji, another generator or placeholders; store screenshots are real captures.
- **Owner authorization** is required to create release tags, publish installers, submit to a Store or delist.
- **Clever return nudges (mobile apps & games).** Every RunLumi **mobile app and game** must ship **very clever, smart, authentic — and, where fitting, unconventional — local return nudges** that invite users back naturally every few days (grounded in real local state, opt-in, capped, respecting quiet hours, zero AI slop or guilt). Applies to any mobile app or game companion, not standalone desktop utilities by default.

## Telemetry: how to set it up the right way

Policy:
- On by default from the first launch with no prompt. A "Share anonymous usage statistics" switch in each app's Settings turns it off; off wipes the queue and install id and stays off.
- A build without endpoint and key is silent: it stores and sends nothing and the switch is disabled. Content is never sent.

New app: `python3 tools/foundry.py new <slug> --name "<Name>"` wires everything from `templates/foundry-window-app`. Do not hand-copy an older app. The wiring is:
- `src/<Pascal>.App/<Pascal>.App.csproj` references `libs/Foundry.Telemetry`, and `<Pascal>.slnx` lists it with `libs/Foundry.Storage`.
- `App.xaml.cs` calls `Foundry.UsageStatistics.Start("<lowercase appId>", "<slug>")` in `OnLaunched` and `Foundry.UsageStatistics.Stop()` on `window.Closed`. `shared/UsageStatistics.cs` is compiled in by `Directory.Build.targets`.
- `MainWindow.xaml` has the Settings flyout with `ToggleSwitch x:Name="ShareUsageToggle"`, its note and the privacy link; `MainWindow.xaml.cs` calls `Foundry.UsageStatistics.Bind(ShareUsageToggle)`. Strings live in `Strings/<locale>/Resources.resw`; add every shipped locale ([localization](docs/agents/localization.md)).
- MSIX capability: `<Capability Name="internetClient" />`, already in the shared `templates/msix/Package.appxmanifest.tpl`. Apps carry no copy.

Build variables: `Directory.Build.targets` reads the MSBuild properties `FoundryTelemetryEndpoint`, `FoundryTelemetryKey`, `FoundryTelemetryKid` (default `v1`), `FoundryTelemetryEnvironment` (default `development`) and `FoundryTelemetryDistribution` (default `direct`), and embeds them as assembly metadata that `Foundry.Telemetry` reads at start.
- CI: repository secrets `TELEMETRY_ENDPOINT`, `TELEMETRY_KEY`, `TELEMETRY_KID`. `release-dispatcher.yml` passes them to `_build-winui-app.yml` (publish step, `production`, `direct`). `msix-package.yml` uses them for the `store` flavor only (`production`, `microsoft_store`). Both set them as environment variables. Pull-request, check, test-flavor and `ui-capture.yml` builds get none.
- Local: nothing in this repo maps `TELEMETRY_*` to the property names. A local release build is configured only if the `FoundryTelemetry*` environment variables are already set (never `-p:` arguments). Otherwise build without them and say so.
- Missing values do not fail a build: both workflows print a `::warning::` and the exe is silent. `docs/RELEASE.md` says such a candidate must not be published, so look for that warning before any release. One of endpoint and key without the other, or a malformed value, fails the build with a message that names the property and never the value.

Guard and checks: `python3 tools/foundry.py validate` fails when an app lacks the project reference, `Start` with its own lowercase `appId` and slug, `Stop`, the labelled `ShareUsageToggle`, the privacy URL in XAML or the `Bind` call. It also fails if the MSIX template loses `internetClient` or `Directory.Packages.props` gains an analytics SDK. Before a PR run:
- `python3 tools/foundry.py validate`
- `python3 -m unittest discover -s tools/tests -v` (`tools/tests/test_telemetry.py` is the guard test)
- `dotnet test libs/Foundry.Telemetry.Tests/Foundry.Telemetry.Tests.csproj -c Release` (CI runs it on Linux; it uses the public key in `libs/Foundry.Telemetry.Tests/vector.json`)
- `python3 tools/foundry.py check <slug>` for the app you changed (needs Windows and the .NET SDK)

Identity and disclosure:
- The app id is `appId` from `apps/<slug>/app.foundry.json`, lowercased (`windowsfoundry.<pascal>`), sent with environment `production` or `development`.
- The privacy policy is `https://runlumi.app/windows/privacy/`, built from `site/src/components/PrivacyPage.astro` (page `site/src/pages/privacy.astro`). Change it together with [telemetry.md](docs/agents/telemetry.md) when the data changes.
- The Partner Center usage-data declaration and listing text are in [store-listing](docs/agents/store-listing.md#privacy-declaration-and-usage-statistics). Agents may enter them ([Store declarations](#store-declarations-agents-may-decide)); write the labels in the app's release doc.

Do not:
- Print, log, echo, commit or paste an endpoint, key or key id value, or put one in a workflow file, test or doc. Tests use `vector.json`.
- Read the owner's key backup. If a real value is missing, stop and ask the owner.
- Send an event outside the allowlist (`first_open`, `session_start`, `session_end`, `active_day`, `telemetry_queue_loss`) or add a free-text property. A coarse event such as `feature_used` needs `TelemetryPolicy.Allow` with enumerated values, owner approval, and updated privacy and store text and tests.
- Bypass the package age guard that blocks packages published in the last 7 days, or add a third-party analytics SDK.
- Give preview, test, emulator or smoke runs the real key.

Canonical cross-product guide: https://github.com/RunLumi/telemetry/blob/main/docs/ADOPTING.md. Windows details and the text that must match: [telemetry.md](docs/agents/telemetry.md). State in the PR what you could not verify (signed build, real send, store forms, translations).

## Store declarations: agents may decide

Owner decision, 2026-12-23: once the owner has authorized publishing an app, agents fill in and save its Store declarations themselves, without asking about each one. This does not replace the owner authorization to submit, release or delist.

Agents may decide:

- Age rating: answer the questionnaire from what the app does, and accept the IARC Terms of Use box that saving a rating requires.
- Category, support contact already on the account, system requirements and product declarations.
- Privacy: say that usage statistics are sent and link `https://runlumi.app/windows/privacy/`.
- Price: free, all markets, no trial, unless the app's docs say otherwise.
- Restricted capability reasons, such as why a desktop app needs `runFullTrust`.

Safe and sane choices:

- Truth first. Check the code, `PRODUCT.md` or a test before answering; never pick an answer to get a lower rating or a faster review.
- When unsure, choose the answer that discloses more or claims less. Leave "tested to meet accessibility guidelines" off without recorded evidence.
- Record the answers in the app's release doc.

Still ask the owner:

- Any other agreement or legal statement, and any question the app and its docs cannot answer.
- Paid prices, trials, tax, payout, identity or business verification, and account settings.
- Passwords, codes and keys: the owner enters these.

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
