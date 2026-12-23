# Store listings, ASO and offline claims

> Load on demand: before writing or changing a Store listing, title, description, keyword, screenshot plan or any public claim such as offline, private, no ads or two player. Part of the agent contract; the core rules in [AGENTS.md](../../AGENTS.md) always apply.

## Long-tail publishing and offline ASO

Plan toward **500 distinct experiences across four Foundries**, including substantive activities inside suites. The provisional share here is 50 experiences. Track standalone store listings separately. Follow the [portfolio roadmap](../ROADMAP.md#long-tail-portfolio-plan) before selecting work, changing a title or preparing a store update. Existing approval and release requirements apply.

- For each listing, record market, locale, one primary search phrase, buyer or player, competing alternative and the specific job or mechanic that earns a separate product. Check existing listings for overlap. Consolidate variants that serve the same intent.
- Use PRODUCT.md and the stable competitive spec ID. Describe a specific Windows task in Store copy and on the download page. Measure Store and direct downloads separately. Keep the signed canary and competitive gates.
- For every title review, record the current name, a natural localized challenger, why offline use matters and where the term belongs. Use the title only when it improves clarity. Otherwise use a supported secondary field, screenshot or description, or omit it. Avoid repeated keywords, cloned listings and literal translations. Check each store’s current metadata rules.
- Demonstrate the advertised task disconnected on the release build, including restart and recovery. State any required initial download or activation. Preserve product identity and IDs. Record proposed edits and evidence before publishing through the normal release process.

## Search intent and direct competition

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

## Product, ASO and offline acceptance tests

For each product and locale, choose **2–4 relevant modifiers** below around one unbranded task. Record the exact query, the reason someone would switch, and a build test for each promise. Lead with the natural local phrase in the title where it fits. Use the subtitle or short description to explain the benefit and screenshot one to show it. Avoid repetition, keyword stuffing and claims the shipped tier cannot prove.

| Search modifiers | Evidence required |
| --- | --- |
| offline, no wifi, no internet, works offline | From a fresh install with radios off, cold-start, complete every core flow, save, relaunch, restore and export without an account. Separately disclose and test optional downloads. Label LAN dependencies explicitly. |
| no subscription, one time purchase, no account, buy once | Keep basic local work free of recurring cloud gates. Where paid access is authorized, prefer a transparent one-time unlock and test continued offline use. |
| no ads, ad free, minimal, no bloat, fast | Open directly into a usable action in under 3 seconds on the slowest supported device. No onboarding carousel, login wall or forced interstitial. Verify ad-free claims across the promised scope. |
| private, local only, no cloud, encrypted, on device | Store locally by default. Exclude third-party ad tracking. Check traffic, logs, backup destinations and encryption boundaries. Say that anonymous usage statistics are sent and can be turned off; never "no telemetry" or "nothing leaves your PC" ([telemetry](telemetry.md)). |
| offline ai, local ai, on device ai, private ai | Test inference disconnected and inspect traffic when connected. No silent remote fallback. Measure model size, latency, memory and unsupported-device behavior. |
| log, tracker, inspector, calculator, offline report | Complete a real field task and generate a usable local PDF or CSV where records are needed. |
| large print, for seniors, big buttons, high contrast, simple | Offer a preset with body text at least 18 pt or platform equivalent, generous targets and a mode meeting WCAG AAA text contrast. Check scaling and clipping. |
| no timer, untimed, relaxed, calm | Make countdown challenges opt-in for relaxed modes. Avoid energy gates and artificial waits. |
| airplane, flight, road trip, travel offline | Aim for a base download below 50 MB where feasible. Measure battery use and test preloaded packs without service. |
| two player, 2 player, same device, pass and play | Start a local round without signup or a lobby. Test private handoff and resume for both players. |

For every product with saved user data or progress, ship offline backup, tested restore and human-readable export (CSV, JSON, PDF or Markdown). Protect sensitive backups and require explicit user action for readable exports. Never dump secrets by default. Record when a stateless tool has nothing to export.

## Privacy declaration and usage statistics

Every app sends anonymous usage statistics ([telemetry](telemetry.md)). In each Store listing:

- Link the privacy policy `https://runlumi.app/windows/privacy/` in the privacy policy URL field.
- In the data collection questions, declare usage data (product interaction: app opens, session length, app version, Windows version, language, country) that is not linked to the user's identity and not used for tracking or advertising. Declare no other data.
- Keep the `internetClient` capability; it exists only for these statistics.
- Description text may say: "Sends anonymous usage statistics (app opens, session length) to our own server. Not linked to you, not used for tracking. Turn it off in Settings." Keep the true promises: no ads, no account, your files and text are never uploaded, works offline.

## Partner Center steps that are easy to miss

- An uploaded package adds a listing for every language it contains, each marked Incomplete. Until a listing is translated, choose Remove for it under Manage Store listing languages; the app keeps the language.
- After the upload, reload the Packages page before Save if the button stays grey. Keep only Windows 10/11 Desktop ticked.
- Submission options then asks why the app needs each restricted capability (500 characters). Use `restrictedCapabilities` in the app's `listing.json` and update it when the app changes.
- A packaged app's writes under `HKCU\Software` stay private to the package. An app that must change a setting other programs read needs `REAL_REGISTRY_APPS` in `tools/foundry_msix.py` and a test that checks from outside the app.
