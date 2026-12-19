// Build-time guard. Reads apps/<slug>/app.foundry.json and evidence.json, and
// fails the build when the site and the repository disagree: a listed app with no site entry, a
// site entry for an app marked unlisted, or a listed app whose status is no longer prototype.
import { apps } from './apps';
import { appSlugs as slugs, evidence, readAppJson } from './evidence';

export interface Manifest {
  readonly slug: string;
  readonly displayName: string;
  readonly status: string;
}

export const manifests: ReadonlyMap<string, Manifest> = new Map(slugs.map((s) => [s, readAppJson<Manifest>(s, 'app.foundry.json')]));

const listed = (slug: string): boolean => evidence.get(slug)?.site.listed === true;
const problems = [
  ...apps.filter((a) => !manifests.has(a.id)).map((a) => `site lists ${a.id}, which has no manifest`),
  ...apps.filter((a) => manifests.has(a.id) && !listed(a.id)).map((a) => `${a.id} has a site entry but evidence.json says unlisted: ${evidence.get(a.id)?.site.reason}`),
  ...slugs.filter((s) => listed(s) && !apps.some((a) => a.id === s)).map((s) => `${s} is listed in evidence.json but has no entry in src/data/apps.ts`),
  ...apps.filter((a) => manifests.get(a.id)?.status !== 'prototype').map((a) => `${a.id} status is ${manifests.get(a.id)?.status}; update the site copy before changing what it claims`),
];
if (problems.length) throw new Error(`Site catalog is out of step with apps/:\n- ${problems.join('\n- ')}`);
