# App and Store localization

> Load on demand: before adding or changing user-visible strings, locales, translations or localized Store text. Part of the agent contract; the core rules in [AGENTS.md](../../AGENTS.md) always apply.

## Language support
- Target more than 30 languages (at least 31 locales, including the en-US source) for every app, in both the app UI and the store listing title and description. Use the same BCP-47 locale list for both; record it and any gaps in the app's PRODUCT.md.
- Keep all user-visible text, including accessible names, errors and installer text, in localization resources with an en-US fallback. Follow the Windows display language by default. Resource loading must work under Native AOT.
- Localize store titles and descriptions for meaning and local search terms, not word for word. Keep the app identity, respect each store's length limits and never claim features the app lacks.
- Check every locale for missing keys, placeholder mismatches, plurals, date/number formats, text expansion and clipping. Include right-to-left and CJK locales and verify them in the real UI.
- Machine or AI translation is acceptable as a draft; label it unreviewed in PRODUCT.md. Count a locale as supported only when both its UI and its store text are complete and checked.
- The public site has its own, larger 60-locale target; see [Site languages](website.md#site-languages-top-60). Prefer app locales from that list so app pages, Store listings and the site point to each other in the same language.
- **Sequence:** until the [250 Store-ready priority](product-selection.md#first-priority-250-apps-ready-for-store-review) is met, ship en-US first; add other locales once an app is ready for review. Other apps keep en-US with all strings in resources, so adding locales later is mechanical. For a release, ship only the locales that passed human review in the real UI; keep the rest as unreviewed drafts.
- This is a target, not a claim about current apps. Add localization one app at a time; put shared tooling or template changes in their own PR.
