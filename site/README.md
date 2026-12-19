# runlumi.app/windows

Static Astro site for the Windows Foundry apps, served at `https://runlumi.app/windows/`
by an assets-only Cloudflare Worker (`runlumi-windows`). The Worker claims only the
`runlumi.app/windows` and `runlumi.app/windows/*` routes, so the root site and the
`/apps` and `/mac-apps` sites keep their own Workers.

## What it publishes

- `/windows/`: hub with the status ledger, app shelves and FAQ (`ItemList` and `FAQPage` JSON-LD).
- `/windows/<product>/`: one page per listed app (`SoftwareApplication`, `BreadcrumbList`).
- `/windows/sitemap.xml`, `/windows/llms.txt`, `/windows/llms-full.txt`: for search and answer engines.

## Keeping it true

- Product copy lives in `src/data/apps.ts`. Every sentence must be backed by the app's
  `PRODUCT.md` or `docs/STORE_RELEASE_TRACKER.md`. Update `factsCheckedOn` in
  `src/data/site.ts` when you re-check.
- `src/data/manifests.ts` reads every `apps/*/app.foundry.json` at build time. The build
  fails if an app is missing from the site (or from `unlisted`), or if a listed app's
  status is no longer `prototype`. When an app is released, add its download and
  update the copy before changing its status.
- Icons are copied from `apps/<slug>/assets/` at build time; the site keeps no copy.
- `npm run check` fails on a missing title, description or canonical, invalid JSON-LD,
  a broken internal link, an unresolvable sitemap URL, or any download or Store claim.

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

To deploy by hand: `npx wrangler login`, then `npm run deploy`. Never commit tokens.
