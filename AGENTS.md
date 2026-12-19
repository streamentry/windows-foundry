# Windows Foundry agent contract

Mission: build genuinely useful, accessible, trustworthy Windows utilities with sustainable maintenance. Shipping 1,000 apps is a capacity goal, not a reason to publish clones.

## Long-tail publishing and offline ASO

Plan toward **500 distinct experiences across four Foundries**, including substantive activities inside suites. The provisional share here is 50 experiences. Track standalone store listings separately. Follow the [portfolio roadmap](docs/ROADMAP.md#long-tail-portfolio-plan) before selecting work, changing a title or preparing a store update. Existing approval and release requirements apply.

- For each listing, record market, locale, one primary search phrase, buyer or player, competing alternative and the specific job or mechanic that earns a separate product. Check existing listings for overlap. Consolidate variants that serve the same intent.
- Use PRODUCT.md and the stable competitive spec ID. Describe a specific Windows task in Store copy and on the download page. Measure Store and direct downloads separately. Keep the signed canary and competitive gates.
- For every title review, record the current name, a natural localized challenger, why offline use matters and where the term belongs. Use the title only when it improves clarity. Otherwise use a supported secondary field, screenshot or description, or omit it. Avoid repeated keywords, cloned listings and literal translations. Check each store’s current metadata rules.
- Demonstrate the advertised task disconnected on the release build, including restart and recovery. State any required initial download or activation. Preserve product identity and IDs. Record proposed edits and evidence before publishing through the normal release process.

### Search intent and direct competition

Apply this review to every new concept and every material product or listing update. Start with the most frequent, costly or frustrating problem the target user can demonstrate. Use the phrases below as search hypotheses. Choose one primary intent per locale and only supporting terms that describe the actual experience.

| Intent | Example searches | What the product must deliver before claiming it |
| --- | --- | --- |
| Offline | Offline Chess, Offline Canasta | Complete, save and resume the core activity disconnected. Disclose setup downloads. |
| No WiFi | Solitaire No WiFi | Play with Wi-Fi and cellular disabled, including a cold start. |
| No ads | Sudoku No Ads | Verify all advertised modes and tiers. If only a paid tier removes ads, name that tier explicitly. |
| Large print | Large Print Word Search | Keep the grid, clues and controls legible at larger sizes on the smallest supported screen. |
| Seniors | Card Games for Seniors | Observe older players starting, playing and recovering from mistakes without assistance. |
| Two players | Two Player Checkers | Two people can finish a match. Name the mode, such as pass-and-play, local network or online. |
| No timer | Sudoku Without Timer | Let people finish without a countdown, timeout or time penalty. |
| Travel | Airplane Games Offline | Test airplane mode, interruptions, restart and recovery during a trip. |
| Privacy | Private Offline Journal | Verify storage, backups, deletion and outbound traffic. Explain any optional sharing. |
| Professional | Offline Temperature Log | Complete a real shift offline and produce a usable record. Avoid unsupported compliance claims. |
| Local AI | Offline Voice Transcriber | Run inference disconnected on supported hardware. State model size, setup and device limits. |
| Ownership | PDF Editor No Subscription | Verify purchase terms, ongoing access and export. Name any separately billed services. |

### Product, ASO and offline acceptance tests

For each product and locale, choose **2–4 relevant modifiers** below around one unbranded task. Record the exact query, the reason someone would switch, and a build test for each promise. Lead with the natural local phrase in the title where it fits. Use the subtitle or short description to explain the benefit and screenshot one to show it. Avoid repetition, keyword stuffing and claims the shipped tier cannot prove.

| Search modifiers | Evidence required |
| --- | --- |
| offline, no wifi, no internet, works offline | From a fresh install with radios off, cold-start, complete every core flow, save, relaunch, restore and export without an account. Separately disclose and test optional downloads. Label LAN dependencies explicitly. |
| no subscription, one time purchase, no account, buy once | Keep basic local work free of recurring cloud gates. Where paid access is authorized, prefer a transparent one-time unlock and test continued offline use. |
| no ads, ad free, minimal, no bloat, fast | Open directly into a usable action in under 3 seconds on the slowest supported device. No onboarding carousel, login wall or forced interstitial. Verify ad-free claims across the promised scope. |
| private, local only, no cloud, encrypted, on device | Store locally by default. Exclude third-party ad tracking. Check traffic, logs, backup destinations and encryption boundaries. |
| offline ai, local ai, on device ai, private ai | Test inference disconnected and inspect traffic when connected. No silent remote fallback. Measure model size, latency, memory and unsupported-device behavior. |
| log, tracker, inspector, calculator, offline report | Complete a real field task and generate a usable local PDF or CSV where records are needed. |
| large print, for seniors, big buttons, high contrast, simple | Offer a preset with body text at least 18 pt or platform equivalent, generous targets and a mode meeting WCAG AAA text contrast. Check scaling and clipping. |
| no timer, untimed, relaxed, calm | Make countdown challenges opt-in for relaxed modes. Avoid energy gates and artificial waits. |
| airplane, flight, road trip, travel offline | Aim for a base download below 50 MB where feasible. Measure battery use and test preloaded packs without service. |
| two player, 2 player, same device, pass and play | Start a local round without signup or a lobby. Test private handoff and resume for both players. |

For every product with saved user data or progress, ship offline backup, tested restore and human-readable export (CSV, JSON, PDF or Markdown). Protect sensitive backups and require explicit user action for readable exports. Never dump secrets by default. Record when a stateless tool has nothing to export.

### Choosing what to build or improve

1. **Rank demand before coding.** Compare the proposed work with improving an existing title for the same audience. Record the storefront, locale, date and sources in the product brief. Favor repeated user problems with evidence of search demand, repeat use or spending. Seek two independent signals such as store acquisition data and recent reviews across competing products. Mark missing data unknown. Autocomplete, chart rank and a launch spike alone cannot establish demand.
2. **Compete with current leaders.** Before feature coding, compare 3–5 leading direct competitors. Use dated top-grossing evidence for the category and storefront where available. Otherwise mark grossing rank unknown and cite observable proxies such as charts and recent review activity. Group recent 1–3 star reviews by repeated complaint, record sample sizes and dates, and choose the most consequential recurring pain. Benchmark the frequent task in taps, time or errors and define the improvement that would justify switching. If evidence is sparse, test with users before treating the pain as established. Include the strongest free or built-in alternative and a paid leader where relevant. Record names, links, versions, prices and why each is comparable. Keep competitor names out of keyword fields. Use original branding, assets and interactions.
3. **Win a task users care about.** Reproduce a recurring complaint on the current rival where possible. Before building, write down the user, task, baseline, target improvement and stop condition. Run the same task on comparable devices and record failures as well as wins. Keep untested comparisons labeled as hypotheses. If users see no meaningful advantage, narrow the scope, improve an existing product or park the idea.
4. **Measure the result.** Compare search discovery, completion, repeat use and net contribution against the previous listing and sibling titles. Check displacement across the portfolio. Expand only when the gain persists beyond launch and meets the existing Foundry gates. Avoid separate releases for synonymous keywords.

For File Organizer, benchmark the same inbox against Explorer and a popular organizer. Measure handoff time, incorrect moves and complete recovery.

### Standalone listing or suite

Apply this decision to every existing product at its next update and to new proposals before scaffolding. Compare the closest sibling and a current category leader side by side. Default to an existing app, mode or themed suite when the audience, core interaction and return reason overlap. A standalone release needs an independent user need, substantial distinct functionality, a recognizable experience and an owner who can support it. A new keyword, skin, difficulty, region or rules toggle alone fails. Keep a suite coherent with shared progress or work history, direct entry to favorites and offline resume. Make it easy to reach each activity without browsing a catalog.

Record the decision, alternatives, evidence, cost and review date in the product brief. For live titles, preserve access, purchases, saves, files and accessibility. Require an explicit migration and rollback plan before consolidation. Never delist automatically. Review [Apple 4.3 and 5.6.1](https://developer.apple.com/app-store/review/guidelines/) and [Google Play repetitive content](https://support.google.com/googleplay/android-developer/answer/9899034) where applicable. Verify current SDK, privacy, ratings, testing and submission requirements per account and channel before each release.

### Product-specific design and store art

- Every app, game and suite activity needs its own design direction. Document the audience, visual reference, signature interaction, screen hierarchy and one unconventional choice that improves the job or play. Define typography and scale, contrast, spacing, controls, icons, illustration, feedback, motion and reduced motion. Reuse engines, accessibility primitives and platform conventions. Keep suite navigation predictable while giving each activity its own visual logic.
- Review first use, active work or play, completion, interruption, error and return on real target devices. Hide names, logos and color in side-by-side captures. If reviewers cannot recognize the product by layout and behavior or explain why the design helps, revise it. Benchmark time to first useful action and unaided completion against the leading alternative. Reject novelty that harms readability or recovery.
- Art-direct an original icon, screenshot sequence and every applicable banner, feature graphic, preview and promotional crop. Lead with the real outcome or playable moment, then show the distinctive interaction and a verified benefit. Use current build captures with realistic synthetic data. No invented UI, generic device mockups, placeholder art, copied trade dress or unsupported claims.
- Review each localized asset at search-thumbnail and full size, on narrow and wide surfaces. Check focal point, legibility, safe crops, contrast, text expansion and consistency with the shipped experience. Retain editable sources, rights, build ID and approved exports. Compare conversion and first-task completion after changing one asset at a time.

### Required review feature for returning users

Every eligible store build must implement a native review request at a natural pause after repeat use. Define a meaningful completion event per product. Default to three completed tasks or rounds across at least three distinct local days. Count every completed round regardless of outcome. Wait until work is saved and the user is idle. Use one shared budget across a suite, never one per mode.

- Persist only local day counts, completion count, last attempt date and version. Reserve the attempt atomically before invoking the API. Allow at most one attempt per version and one per 120 days across updates, whichever is stricter. Respect platform suppression. Never retry on dismissal, failure or an invisible prompt. A new attempt requires a later qualifying session after both limits expire.
- Never interrupt launch, onboarding, active tasks, purchases, sensitive workflows, errors or permission dialogs. Never use notifications, custom rating dialogs, satisfaction screening, rewards, positive-only selection or requests for a specific score. Keep support available to everyone. Suppress requests in child-directed contexts and where channel rules prohibit them. Record channel exceptions and use optional user-initiated feedback for unsupported builds.
- Document the trigger, platform integration and suppression cases. Verify fresh install, eligible return, loss or win, duplicate events, restart, update, offline operation and unavailable API. A request is neither a guaranteed display nor a submitted review. Use aggregate store reports for ratings and written reviews per 1,000 first downloads over comparable periods. Monitor return rates and complaints. Disable intrusive triggers if experience deteriorates.

Use [StoreContext.RequestRateAndReviewAppAsync](https://learn.microsoft.com/en-us/uwp/api/windows.services.store.storecontext.requestrateandreviewappasync) for supported Microsoft Store builds with the owning window initialized. File Organizer should make the before-and-after file paths and undo action visible. Ask after the user closes the reconciliation report, never during moves or recovery.

## Offline-first product strategy

Choose recurring jobs where working locally removes a real obstacle such as an upload restriction, poor connectivity, latency or loss of access. In PRODUCT.md, name the user, current workaround, local input, expected result and measurable advantage over the best alternative. Reject a proposal whose only advantage is an offline badge.

- Keep launch, the core task, saving, reopening and applicable export or recovery usable without connectivity, a service account or a live license check after documented setup. Disclose any initial activation or asset download before users commit. Test first launch separately.
- Prefer deterministic local code, then on-device inference where it improves outcomes. Document device limits, model size and recovery from interrupted downloads. Never silently switch to remote processing.
- Keep network features optional and isolated. Document the destination, purpose, data sent and failure behavior. Require informed opt-in before sending content. Preserve the telemetry-free baseline. A timeout, revoked permission or unavailable service must leave local work intact.
- Before release, run the [offline checks](docs/ROADMAP.md#offline-release-checks) on the shipping build. Record missing evidence as unverified. Block release for a broken core path, data loss or undisclosed transmission. Limit public claims to the tested scope.

## Idea intake registry

Record newly supplied concepts in the shared [idea registry](ideas/README.md). Preserve source IDs and explicitly link possible duplicates to `docs/products/competitive-specs.json`. Keep market claims, pricing and revenue statements unverified until sourced. Registry entries do not change the original stable product IDs or authorize implementation.

## Key criterion: much better than the market
Every app must be much better at its core job than the best free and paid alternatives. This decides what to build, continue and release; parity, a nicer look or a longer feature list is not enough.
- Name the core job and the strongest incumbents in PRODUCT.md before building, and state what will make the app much better for the user.
- Minimum bar, measured on the same tasks and machine: at least 30% lower median task time, or a verified important outcome the incumbents cannot achieve with reasonable effort. The app-specific gate in its brief must also pass, with no critical safety regression. Follow the superiority contract in docs/products/WORKFLOW_SUPERIORITY_V2.md.
- Outside the core job, do not be clearly worse than incumbents in reliability, speed, accessibility or ease of use; record any accepted trade-off in PRODUCT.md.
- Put effort into the largest measured gap first. Re-run the comparison before each release and when an incumbent ships a relevant major change.
- If the bar is not met, keep the app a prototype and improve, narrow, pivot or retire it. Do not release it. Until it is measured, call the advantage a hypothesis.

## Working rules
Read app metadata, PRODUCT.md, DESIGN.md, docs/ARCHITECTURE.md and docs/QUALITY.md before modifying an app.
- Work in one app boundary at a time unless a platform change is explicitly required. Create independent branches and small PRs. Use the generator; do not copy random older apps.
- Root package pins and build policy are the only source of truth. Never make a global solution, cross-app reference, unreviewed global dependency, runtime code generation in AOT code, or automatic network upload of user data.
- Prefer native controls, keyboard-first navigation, accessible names, DPI scaling, system theme, localization-ready strings, minimal copy, obvious feedback and local-first behavior.
- Write regression tests for real behavior; avoid assertion-free tests and coverage gaming. Use synthetic fixtures. Run foundry validate, check and affected. For release, require both AOT architectures as applicable, real installer/update/rollback tests, accessibility and security evidence.
- Never label a build signed, tested, released or production-ready without observable evidence. Never bypass gate failures. Do not create release tags or publish installers without owner authorization.
- Update each app's PRODUCT.md and docs/ROADMAP.md with verified progress, failed checks, next actions and blockers. Close obsolete plans.
- For shared changes, review affected apps and keep old APIs compatible; isolate risky migrations by module/version. Prefer an additive change over a forced migration.

## Website: runlumi.app/windows
The public site in `site/` describes every app. Keep it true and current in the same PR as the app change. Read site/README.md first.
- **New app:** add an entry to `site/src/data/apps.ts`, or to `unlisted` with a reason (internal, hold, parked). The build fails if an app folder is neither. Use the registry name and hue from docs/DESIGN_SYSTEM.md, a stable URL `path` from the product name, and one primary search `phrase` from PRODUCT.md. Choose the category whose existing apps share its audience.
- **App update:** when an app's job, abilities, limits, name, status or measured results change, update its entry and `factsCheckedOn` in `site/src/data/site.ts`. Parking or holding an app moves it to `unlisted`. Never change an app's `path` once published; if you must, keep a redirect.
- **Claims:** every sentence needs support in PRODUCT.md or docs/STORE_RELEASE_TRACKER.md. Quote a measured result only with its caveat (fixture source, author, missing incumbent run). Present offline, privacy and no-telemetry statements as design until the offline and traffic checks are recorded. No download, Store or price claim until the tracker records a public release. On release, add the real download or listing link and update the status guard in `site/src/data/manifests.ts` in the same PR.
- **SEO:** one natural, unbranded search phrase per page in the title; a specific description; plain headings that name the task; no keyword stuffing, synonym pages or competitor names in titles. Keep canonicals, sitemap and JSON-LD (`SoftwareApplication`, `BreadcrumbList`, `ItemList`, `FAQPage`) generated from the catalog rather than hand-written.
- **GEO:** keep llms.txt and llms-full.txt accurate. They are generated from the same catalog and FAQ, so fix facts at the source. Write self-contained, quotable sentences that state who the app is for, what it does, what it never does and its status. Update the FAQ when a common question's answer changes.
- **Checks:** run `npm ci && npm run build && npm run check` in `site/` before the PR. For layout changes, also check 320, 768 and 1440 px in light and dark. Pushes to main that touch the site, an app manifest, icon or PRODUCT.md, or the release tracker deploy automatically through `.github/workflows/site.yml`; confirm the run and its smoke test passed.

### Site languages: top 60
Multilingual SEO and GEO are how most users will find these apps, so the site targets **60 locales**: en-US plus the 59 largest language markets by internet and Windows users, ranked with dated sources. Include right-to-left (such as ar, he, fa, ur) and CJK locales. Today the site is English only. This is a target, not a claim.
- **Source of truth:** keep the ranked BCP-47 locale list, its sources and each locale's review status in one catalog file (`site/src/data/locales.ts`). Generate routes, hreflang, sitemaps, JSON-LD and llms files from it. Never hand-write per-locale pages.
- **URLs:** keep en-US at its current paths. Serve other locales under a stable prefix such as `/windows/<locale>/<path>`. Never change a published localized path. If you must, keep a redirect. Do not redirect automatically by IP or browser language. Offer a visible language switcher instead.
- **SEO per locale:** research one natural local search phrase for each page and locale. Reuse the app's localized Store phrase from PRODUCT.md where one exists. Localize for meaning and search intent, not word for word, and add no extra keywords or synonym pages. Each page needs a self-referencing canonical, reciprocal `hreflang` for every published locale plus `x-default`, the correct `<html lang>` and `dir`, `og:locale` with alternates, `inLanguage` in JSON-LD, and localized title, description and headings.
- **GEO per locale:** generate `llms.txt`, `llms-full.txt` and the FAQ for each locale from the same catalog. List all locales in the root llms.txt. Write self-contained, quotable sentences in each language that state who the app is for, what it does, what it never does and its status.
- **Claims parity:** a localized page may not say more than the en-US source. When facts change, update every locale in the same PR, or unpublish the stale ones. A site page in a language does not mean the app UI is available in that language. State each app's actual supported UI languages from its PRODUCT.md.
- **Quality gate:** machine or AI translation is allowed as a draft. Mark it `unreviewed` in the locale catalog and get human review first for locales with the most traffic. Publish a locale, and list it in hreflang and sitemaps, only after the build checks pass for it. The build must fail on missing or leftover English strings, placeholder mismatches, broken hreflang reciprocity, and title or description length overruns. Check RTL and CJK layouts at 320, 768 and 1440 px in light and dark.
- **Rollout:** put shared i18n tooling in its own PR first. Then add locales in ranked batches. Measure search impressions, clicks and AI-referral traffic per locale in Search Console and similar tools. Expand when the earlier batches gain traffic without quality complaints.

## Design system and original art
Every app must look and feel like its own product while behaving like a native Windows app.
- Each app has `apps/<slug>/DESIGN.md`. Read it and docs/DESIGN_SYSTEM.md before any UI, icon, store art or copy change, and update it in the same PR when the design changes. `foundry validate` fails without it.
- It must be excellent, not a filled-in form: one idea taken from the app's core job, a signature element that makes that job faster or clearer, its own palette with measured contrast, layout, states, motion, voice, logo and art brief, things to avoid and testable acceptance. If it would still make sense with another app's name on it, rewrite it.
- Keep identities distinct. Check the registry in docs/DESIGN_SYSTEM.md before choosing a hue, logo silhouette or signature element, and add the new app's row.
- Create logos, icons, illustrations and store art with the Codex agent's built-in image generation, using the brief in DESIGN.md. Other agents (including Claude Code) delegate this step to Codex. If Codex image generation is unavailable, record the asset as missing; do not substitute stock art, clip art, emoji, another generator or a generic placeholder.
- Explore at least three different logo directions, then choose by legibility at 16, 24, 32 and 48 px, in light, dark and high contrast, next to the other apps' icons. Refine the choice and export clean transparent PNG and multi-size ICO files; redraw it as vector when small sizes blur.
- Never put private data, user files, secrets or third-party logos, characters or living artists' names in a prompt. Do not generate text inside images; set real, localizable text separately. Store screenshots must be real captures of the shipping build, never generated.
- Save final assets in `apps/<slug>/assets/` and record the prompt, tool, date, edits, reviewer and similarity check for each in `assets/README.md`. An image is not done until someone has looked at it at its real sizes.
- Use native Fluent icons for commands. Art must never replace a label, carry meaning alone, slow startup or push the core task off the first screen.

## Language support
- Target more than 30 languages (at least 31 locales, including the en-US source) for every app, in both the app UI and the store listing title and description. Use the same BCP-47 locale list for both; record it and any gaps in the app's PRODUCT.md.
- Keep all user-visible text, including accessible names, errors and installer text, in localization resources with an en-US fallback. Follow the Windows display language by default. Resource loading must work under Native AOT.
- Localize store titles and descriptions for meaning and local search terms, not word for word. Keep the app identity, respect each store's length limits and never claim features the app lacks.
- Check every locale for missing keys, placeholder mismatches, plurals, date/number formats, text expansion and clipping. Include right-to-left and CJK locales and verify them in the real UI.
- Machine or AI translation is acceptable as a draft; label it unreviewed in PRODUCT.md. Count a locale as supported only when both its UI and its store text are complete and checked.
- The public site has its own, larger 60-locale target; see [Site languages](#site-languages-top-60). Prefer app locales from that list so app pages, Store listings and the site point to each other in the same language.
- This is a target, not a claim about current apps. Add localization one app at a time; put shared tooling or template changes in their own PR.

## Model routing (maximize accepted work per dollar)
Goal: the most *accepted* work (passing checks, merged, no rework) per token and dollar. A cheap model that needs a redo costs more than the right model once. Route each task to the cheapest tier that will get it right first time.

| Tier | Claude Code | Codex | Use for |
| --- | --- | --- | --- |
| Plan / think | Opus (`model: opus`) | largest model | Planning and decomposing work, architecture and shared/platform changes, competitive and product decisions, security, AOT, release gating, cross-app review, final review of sub-agent diffs, debugging non-obvious failures. |
| Build | Sonnet (`model: sonnet`) | mid model | Implementing a planned change inside one app: multi-file features, non-trivial tests, refactors, localization passes, DESIGN.md/PRODUCT.md drafting from a clear brief, site entries. |
| Mechanical | Haiku (`model: haiku`) | Luna | Read-only searches and inventories, single-file edits, renames, generator boilerplate, lint/format fixes, straightforward tests, ROADMAP/PRODUCT status updates, running checks and summarizing output. |

- **Plan once, execute cheaply.** Opus writes the plan and the briefs; Sonnet and Haiku execute them. Opus should not do bulk typing, file sweeps or log reading that a cheaper tier can do from a good brief.
- **Brief precisely.** Each brief names the target files, the app boundary, acceptance criteria, the checks to run and what not to touch. A vague brief wastes the savings. If you cannot write a clear brief, the task still needs Opus thinking.
- **Run independent work in parallel** in one message, each sub-agent scoped to disjoint files. Never have two writers on the same files.
- **Keep context small.** Delegate wide reads and searches so only conclusions return to the Opus context. Read file ranges, not whole large files. Don't re-read files just edited or re-derive settled decisions.
- **Don't over-delegate.** A task of a few tool calls whose target is known is cheaper done directly than briefed to a sub-agent.
- **Verify before accepting.** The planning agent reviews the diff and check results; a sub-agent's report is not evidence on its own.
- **Escalate, don't retry.** If a sub-agent fails twice or the task proves ambiguous, move it up one tier (Haiku → Sonnet → Opus) instead of retrying at the same tier. Note recurring escalations so future routing starts at the right tier.
- Effort level follows the same rule: low effort for mechanical work, higher only where reasoning quality changes the outcome.

Definition of done: documented acceptance criteria satisfied, tests pass, no regressions, reviewable diff, evidence linked, no unreviewed side effects.

## Competitive product gate
Before implementing an app, read docs/products/COMPETITIVE_STRATEGY.md and competitive-specs.json; pick the smallest differentiated workflow, not a generic competitor clone. Record incumbent versions, fixtures, reproducible benchmark results and observed user evidence before claiming superiority. Preserve free safety/recovery/accessibility. Do not promote HOLD ideas or start bulk builds without demand evidence. The original 20 idea IDs remain stable; #9/#13 share products #1/#4.


Read docs/products/WORKFLOW_SUPERIORITY_V2.md and the linked per-idea brief before starting product work. V2 is authoritative for differentiation; preserve existing app identity. Do not claim a gap based on features already present in incumbents. Build the smallest comparative experiment, not a broad clone. Record measured baseline, negative results and stop conditions. No paid gate for safety, accessibility, export or recovery.
