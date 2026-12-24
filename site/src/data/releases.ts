// Which apps are public in the Microsoft Store, read from docs/STORE_RELEASE_TRACKER.md, the one
// record of releases. A released row starts its Store state with:
//   **Live** since YYYY-MM-DD: [Store listing](https://apps.microsoft.com/detail/<Store ID>).
// Plain Node so the build and scripts/check-build.mjs share it.
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

export interface Release {
  readonly since: string;
  readonly url: string;
}

const tracker = readFileSync(resolve(process.cwd(), '..', 'docs', 'STORE_RELEASE_TRACKER.md'), 'utf8');
const found = new Map<string, Release>();
for (const line of tracker.split(/\r?\n/)) {
  const row = line.match(/^\| `([\w-]+)` \|/);
  if (!row || !line.includes('**Live**')) continue;
  const m = line.match(/\| \*\*Live\*\* since (\d{4}-\d{2}-\d{2}): \[Store listing\]\((https:\/\/apps\.microsoft\.com\/detail\/([0-9A-Z]{12}))\)\. Store ID `([0-9A-Z]{12})`/);
  if (!m || m[3] !== m[4]) throw new Error(`Tracker row for ${row[1]} says Live, but its date, listing link or Store ID is missing or does not match`);
  found.set(row[1], { since: m[1], url: m[2] });
}

export const releases: ReadonlyMap<string, Release> = found;
