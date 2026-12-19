// Reads apps/<slug>/evidence.json, the single source for whether an app is listed on the site and for
// its measured results (validated by `python tools/foundry.py validate`). Plain Node so the build and
// the i18n scripts (node --experimental-strip-types) share it.
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

export interface Result {
  readonly id: string;
  readonly result: string;
  readonly caveat: string;
  readonly date: string;
  readonly source: string;
  readonly public: boolean;
}

export interface Evidence {
  readonly site: { readonly listed: boolean; readonly reason?: string };
  readonly results: readonly Result[];
}

// Resolved from the site folder (npm scripts run there); import.meta.url points into the bundle at build time.
export const appsDir = resolve(process.cwd(), '..', 'apps');
if (!existsSync(appsDir)) throw new Error(`Cannot find ${appsDir}. Run the site's npm scripts from the site/ folder.`);

/** App folders that have a manifest. */
export const appSlugs: readonly string[] = readdirSync(appsDir, { withFileTypes: true })
  .filter((d) => d.isDirectory() && existsSync(join(appsDir, d.name, 'app.foundry.json')))
  .map((d) => d.name);

export const readAppJson = <T>(slug: string, file: string): T =>
  JSON.parse(readFileSync(join(appsDir, slug, file), 'utf8')) as T;

export const evidence: ReadonlyMap<string, Evidence> = new Map(
  appSlugs.map((s) => [s, readAppJson<Evidence>(s, 'evidence.json')]),
);

/** The newest public measured result for an app, if any. */
export const headlineResult = (slug: string): Result | undefined =>
  [...(evidence.get(slug)?.results ?? [])].filter((r) => r.public).sort((a, b) => b.date.localeCompare(a.date))[0];
