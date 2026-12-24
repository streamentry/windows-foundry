# runlumi.app/windows

Static Astro site for the Windows Foundry apps, served at `https://runlumi.app/windows/`
by an assets-only Cloudflare Worker (`runlumi-windows`). The Worker claims only the
`runlumi.app/windows` and `runlumi.app/windows/*` routes, so the root site and the
`/apps` and `/mac-apps` sites keep their own Workers.

## What it publishes

- `/windows/`: hub with the status ledger, app shelves and FAQ (`ItemList` and `FAQPage` JSON-LD).
- `/windows/<product>/`: one page per listed app (`SoftwareApplication`, `BreadcrumbList`).
- `/windows/guides/<guide>/`: a fix for one Windows problem that a listed app also handles
  (`TechArticle`). Text and commands live in `src/data/guides.ts`; the home page, the app's page,
  the sitemap and `llms.txt` link it.
- `/windows/privacy/`: the apps' privacy policy (anonymous usage statistics). Every app's Settings flyout links
  it; keep it in line with `docs/agents/telemetry.md`.
- `/windows/sitemap.xml`, `/windows/llms.txt`, `/windows/llms-full.txt`: for search and answer engines.
- `/windows/<locale>/…`: the same pages, `llms.txt` and `llms-full.txt` in each published language.
  Today only en-US is published.

## Languages

The site targets 60 locales (AGENTS.md, "Site languages: top 60"). The list, its draft
ranking, URL paths and each locale's review and publish status live in `src/data/locales.ts`.
Everything else is generated from it: routes, `<html lang dir>`, canonicals, reciprocal
`hreflang` with `x-default`, `og:locale`, JSON-LD `inLanguage`, the sitemap's
`xhtml:link` alternates, per-locale llms files, and the language switcher, which appears
once a second language is built.

- **Source strings:** interface text is in `src/i18n/ui.ts`; catalog and FAQ text stay in
  `src/data/apps.ts` and `src/data/faq.ts`. Never hard-code visible text in a page or layout.
  Product names are marked `translate="no"` and stay in English.
- **Translations:** `src/i18n/translations/<tag>.json`, one entry per key with the English it
  was translated from (`en`) and the translation (`text`). `{placeholders}` and `<em>`/`<strong>`
  must match the English. Set `"same": true` when a string is intentionally identical.
- **Workflow:**
  - `npm run i18n -- status` shows coverage for every locale.
  - `npm run i18n -- sync de-DE` creates or updates a file: it adds new keys, drops removed ones,
    and keeps translations. When the English changes, the entry becomes stale until a
    translator updates both `en` and `text`.
  - `npm run i18n -- check de-DE` lists everything blocking publication.
  - Machine drafts are allowed: set `review: 'machine'` in `locales.ts` and get human review
    for the busiest locales first.
- **Preview:** `SITE_PREVIEW_LOCALES=de-DE npm run build`, or `=pseudo` for the Windows
  pseudo-locales `qps-ploc` (accented, ~40% longer) and `qps-plocm` (mirrored right-to-left),
  then `npm run check:preview`. Preview pages show a banner, and plain `npm run check` fails on
  them, so a preview build cannot be deployed. Use the pseudo-locales to find clipping, RTL
  layout bugs and hard-coded English: the check fails if any English sentence survives on a
  pseudo page.
- **Publishing:** set `published: true` for the locale. The build fails if any string is
  missing, stale, untranslated or has mismatched placeholders, and `npm run check` fails on
  wrong `lang`/`dir`, broken `hreflang` reciprocity, English left on the page, or titles and
  descriptions past the hard limits (100 and 230 characters, East Asian wide characters
  counted twice). Width above 70 and 160 is reported as a warning. Several English pages
  already exceed that soft limit.
- A translated page states the app's own languages by pointing to its product notes. Never
  imply the app's interface is available in the page's language.

## Look

The site follows the Lumi brand ([RunLumi/brand.runlumi DESIGN.md](https://github.com/RunLumi/brand.runlumi/blob/main/DESIGN.md)); the rules for this site are in [docs/DESIGN_SYSTEM.md](../docs/DESIGN_SYSTEM.md#publisher-brand-runlumiappwindows). Tokens live at the top of `src/styles/site.css`; keep the canonical color values unchanged. Light only. Geist is self-hosted from npm; its OFL notice is `public/licenses/geist-OFL.txt`. The header mark `src/assets/brand/lumi-logo.svg` is a copy of the brand file; read its NOTICE before reusing it.

## Keeping it true

- Product copy lives in `src/data/apps.ts`. Every sentence must be backed by the app's
  `PRODUCT.md` or `docs/STORE_RELEASE_TRACKER.md`. Update `factsCheckedOn` in
  `src/data/site.ts` when you re-check.
- `src/data/manifests.ts` reads every `apps/*/app.foundry.json` at build time. The build
  fails if an app is missing from the site (or from `unlisted`), or if a listed app's
  status is no longer `beta`. Release status and Store links come from the **Live** rows
  of `docs/STORE_RELEASE_TRACKER.md`, read by `src/data/releases.ts`.
- Icons are copied from `apps/<slug>/assets/` at build time; the site keeps no copy.
- `npm run check` fails on a missing title, description or canonical, invalid JSON-LD,
  a broken internal link, an unresolvable sitemap URL, a Store link the tracker does not record, or
  any of the language checks above. It runs with Node's TypeScript stripping (Node 22.13+) so it can
  read `src/data/locales.ts`.

## Local use

```sh
cd site
npm ci
npm run build && npm run check
npm run preview   # wrangler dev on the built output
```

## Deploy

Pushes to `main` that touch `site/`, an app manifest, icon or PRODUCT.md, or the release tracker run
`.github/workflows/site.yml`: build, check, then deploy the checked build and smoke-test
the live URLs. Pull requests build and check only. The deploy job needs two repository
secrets:

- `CLOUDFLARE_ACCOUNT_ID`: the RunLumi Cloudflare account ID (already set).
- `CLOUDFLARE_API_TOKEN`: a token scoped to that account with **Workers Scripts: Edit**
  and, for the `runlumi.app` zone, **Workers Routes: Edit**.

After a successful deploy the workflow pings IndexNow (`scripts/indexnow.mjs`) with every sitemap URL, so Bing and other IndexNow engines recrawl changed pages. The key file `public/<key>.txt` is public by design; keep it, or engines stop accepting submissions.

To deploy by hand: `npx wrangler login`, then `npm run deploy`. Never commit tokens.
