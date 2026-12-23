# Choosing and qualifying products

> Load on demand: before choosing what to work on next, and before proposing, selecting, scaffolding, continuing, parking or releasing a product, and before any competitive claim. Part of the agent contract; the core rules in [AGENTS.md](../../AGENTS.md) always apply.

## First priority: 250 apps ready for Store review
Owner decision (2026-12-23): the first priority is to make every app in [ideas/top-250.md](../../ideas/top-250.md) ready for Microsoft Store review. This replaces the earlier one-release-at-a-time rule.
- **Order:** work in rank order. Invoice Inbox (`file-organizer`, rank 1, checklist [docs/releases/file-organizer.md](../releases/file-organizer.md)) and Document Change Evidence (`local-ai-workbench`, rank 2) come first. Finish an app to ready before starting many new ones; several agents may work on different apps in parallel, one app boundary each.
- **One product per job:** before scaffolding, check the [intake registry](../../ideas/README.md) and existing apps. Ideas with the same user, input and outcome become a mode of one app, not separate listings; record the merge in the list. A merged idea counts as done when its host app is ready.
- **Ready for review** means all of these, with evidence in the repo:
  1. Scaffolded with `python3 tools/foundry.py new` (or an existing app), with PRODUCT.md, DESIGN.md and `evidence.json` naming the core job, incumbents and intended advantage.
  2. The core job works end to end, with regression tests on synthetic fixtures; `foundry validate` and `foundry check <slug>` pass, and x64 and ARM64 AOT builds succeed.
  3. Safety, accessibility (keyboard, accessible names, contrast, DPI), localization-ready strings and telemetry wiring meet this contract.
  4. An MSIX `store` package builds in CI, and the Store listing, privacy declaration and real screenshots from `ui-capture.yml` follow [store-listing.md](store-listing.md).
  5. Original Codex art for icon and store assets.
  6. A row in the [release tracker](../STORE_RELEASE_TRACKER.md) marked ready for review, listing every check that could not be verified.
- **Not relaxed:** honest claims, user-data safety, free safety, telemetry rules and original art still apply. A competitive advantage stays a hypothesis in the listing until measured (see below). Store submission, tags and installers still need owner authorization.
- **Platform work** (packaging, certification, signing, listing generation, screenshot capture) comes before per-app work when it removes repeated effort across the 250.

## Key criterion: much better than the market
Every app must be much better at its core job than the best free and paid alternatives. This decides what to build, continue and release; parity, a nicer look or a longer feature list is not enough.
- Name the core job and the strongest incumbents in PRODUCT.md before building, and state what will make the app much better for the user.
- Minimum bar, measured on the same tasks and machine: at least 30% lower median task time, or a verified important outcome the incumbents cannot achieve with reasonable effort. The app-specific gate in its brief must also pass, with no critical safety regression. Follow the superiority contract in docs/products/WORKFLOW_SUPERIORITY_V2.md.
- Outside the core job, do not be clearly worse than incumbents in reliability, speed, accessibility or ease of use; record any accepted trade-off in PRODUCT.md.
- Put effort into the largest measured gap first. Re-run the comparison before each release and when an incumbent ships a relevant major change.
- If the bar is not met, keep the app a prototype and improve, narrow, pivot or retire it. Do not release it. Until it is measured, call the advantage a hypothesis.

## Competitive product gate
Before implementing an app, read docs/products/COMPETITIVE_STRATEGY.md and competitive-specs.json; pick the smallest differentiated workflow, not a generic competitor clone. Record incumbent versions, fixtures, reproducible benchmark results and observed user evidence before claiming superiority. Preserve free safety/recovery/accessibility. Do not promote HOLD ideas or start bulk builds without demand evidence. The original 20 idea IDs remain stable; #9/#13 share products #1/#4.


Read docs/products/WORKFLOW_SUPERIORITY_V2.md and the linked per-idea brief before starting product work. V2 is authoritative for differentiation; preserve existing app identity. Do not claim a gap based on features already present in incumbents. Build the smallest comparative experiment, not a broad clone. Record measured baseline, negative results and stop conditions. No paid gate for safety, accessibility, export or recovery.

## Choosing what to build or improve

1. **Rank demand before coding.** Compare the proposed work with improving an existing title for the same audience. Record the storefront, locale, date and sources in the product brief. Favor repeated user problems with evidence of search demand, repeat use or spending. Seek two independent signals such as store acquisition data and recent reviews across competing products. Mark missing data unknown. Autocomplete, chart rank and a launch spike alone cannot establish demand.
2. **Compete with current leaders.** Before feature coding, compare 3–5 leading direct competitors. Use dated top-grossing evidence for the category and storefront where available. Otherwise mark grossing rank unknown and cite observable proxies such as charts and recent review activity. Group recent 1–3 star reviews by repeated complaint, record sample sizes and dates, and choose the most consequential recurring pain. Benchmark the frequent task in taps, time or errors and define the improvement that would justify switching. If evidence is sparse, test with users before treating the pain as established. Include the strongest free or built-in alternative and a paid leader where relevant. Record names, links, versions, prices and why each is comparable. Keep competitor names out of keyword fields. Use original branding, assets and interactions.
3. **Win a task users care about.** Reproduce a recurring complaint on the current rival where possible. Before building, write down the user, task, baseline, target improvement and stop condition. Run the same task on comparable devices and record failures as well as wins. Keep untested comparisons labeled as hypotheses. If users see no meaningful advantage, narrow the scope, improve an existing product or park the idea.
4. **Measure the result.** Compare search discovery, completion, repeat use and net contribution against the previous listing and sibling titles. Check displacement across the portfolio. Expand only when the gain persists beyond launch and meets the existing Foundry gates. Avoid separate releases for synonymous keywords.

For File Organizer, benchmark the same inbox against Explorer and a popular organizer. Measure handoff time, incorrect moves and complete recovery.

## Standalone listing or suite

Apply this decision to every existing product at its next update and to new proposals before scaffolding. Compare the closest sibling and a current category leader side by side. Default to an existing app, mode or themed suite when the audience, core interaction and return reason overlap. A standalone release needs an independent user need, substantial distinct functionality, a recognizable experience and an owner who can support it. A new keyword, skin, difficulty, region or rules toggle alone fails. Keep a suite coherent with shared progress or work history, direct entry to favorites and offline resume. Make it easy to reach each activity without browsing a catalog.

Record the decision, alternatives, evidence, cost and review date in the product brief. For live titles, preserve access, purchases, saves, files and accessibility. Require an explicit migration and rollback plan before consolidation. Never delist automatically. Review [Apple 4.3 and 5.6.1](https://developer.apple.com/app-store/review/guidelines/) and [Google Play repetitive content](https://support.google.com/googleplay/android-developer/answer/9899034) where applicable. Verify current SDK, privacy, ratings, testing and submission requirements per account and channel before each release.

## Offline-first product strategy

Choose recurring jobs where working locally removes a real obstacle such as an upload restriction, poor connectivity, latency or loss of access. In PRODUCT.md, name the user, current workaround, local input, expected result and measurable advantage over the best alternative. Reject a proposal whose only advantage is an offline badge.

- Keep launch, the core task, saving, reopening and applicable export or recovery usable without connectivity, a service account or a live license check after documented setup. Disclose any initial activation or asset download before users commit. Test first launch separately.
- Prefer deterministic local code, then on-device inference where it improves outcomes. Document device limits, model size and recovery from interrupted downloads. Never silently switch to remote processing.
- Keep network features optional and isolated. Document the destination, purpose, data sent and failure behavior. Require informed opt-in before sending content. Apart from the mandatory anonymous usage statistics ([telemetry](telemetry.md)), nothing is sent by default. A timeout, revoked permission or unavailable service must leave local work intact.
- Before release, run the [offline checks](../ROADMAP.md#offline-release-checks) on the shipping build. Record missing evidence as unverified. Block release for a broken core path, data loss or undisclosed transmission. Limit public claims to the tested scope.

## Idea intake registry

Record newly supplied concepts in the shared [idea registry](../../ideas/README.md). Preserve source IDs and explicitly link possible duplicates to [`docs/products/competitive-specs.json`](../products/competitive-specs.json). Keep market claims, pricing and revenue statements unverified until sourced. Registry entries do not change the original stable product IDs or authorize implementation.
