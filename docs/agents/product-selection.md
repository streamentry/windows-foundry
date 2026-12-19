# Choosing and qualifying products

> Load on demand: before choosing what to work on next, and before proposing, selecting, scaffolding, continuing, parking or releasing a product, and before any competitive claim. Part of the agent contract; the core rules in [AGENTS.md](../../AGENTS.md) always apply.

## One release at a time
The portfolio has many prototypes and no release. Until the **focus app** ships publicly, effort goes to it.
- **Focus app:** Invoice Inbox (`file-organizer`), the owner's first release candidate. Its ordered checklist is [docs/releases/file-organizer.md](../releases/file-organizer.md).
- **Fallback:** if a focus-app gate is blocked on something outside the repo for more than four weeks, propose switching to Document Change Evidence (`local-ai-workbench`). It is read-only, so its safety gate is shortest, and it has the strongest measured lead (50/50 clause edits cited, 0/50 false alarms, against 50/50 false alarms for a line diff tool). Switching needs owner approval.
- **Other apps** get only bug, safety, accessibility and security fixes, plus evidence work: user sessions, incumbent comparisons, measured results and evidence files. No new features, new apps or new locales without owner approval.
- **Platform work** is allowed when the focus app needs it (packaging, certification, signing, update), and should be built so every later app reuses it.
- When the focus app is live, pick the next one by measured lead and shortest remaining gate, and record the decision here.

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
