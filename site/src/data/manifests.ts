// Build-time guard: reads every apps/<slug>/app.foundry.json and fails the build
// if the site lists an app the repo does not have, misses one it does, or would
// show a release the manifest has not recorded.
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { apps, unlisted } from './apps';

export interface Manifest {
  readonly slug: string;
  readonly displayName: string;
  readonly status: string;
}

// Resolved from the site folder (npm scripts run there); import.meta.url points
// into the bundled chunk during the build.
const appsDir = resolve(process.cwd(), '..', 'apps');

function readManifests(): readonly Manifest[] {
  if (!existsSync(appsDir)) throw new Error(`Cannot find ${appsDir}. Run the site's npm scripts from the site/ folder.`);
  return readdirSync(appsDir, { withFileTypes: true })
    .filter((d) => d.isDirectory() && existsSync(join(appsDir, d.name, 'app.foundry.json')))
    .map((d) => JSON.parse(readFileSync(join(appsDir, d.name, 'app.foundry.json'), 'utf8')) as Manifest);
}

export const manifests: ReadonlyMap<string, Manifest> = new Map(readManifests().map((m) => [m.slug, m]));

const problems = [
  ...apps.filter((a) => !manifests.has(a.id)).map((a) => `site lists ${a.id}, which has no manifest`),
  ...[...manifests.keys()].filter((s) => !apps.some((a) => a.id === s) && !(s in unlisted)).map((s) => `manifest ${s} is neither listed nor unlisted with a reason`),
  ...apps.filter((a) => manifests.get(a.id)?.status !== 'prototype').map((a) => `${a.id} status is ${manifests.get(a.id)?.status}; update the site copy before changing what it claims`),
];
if (problems.length) throw new Error(`Site catalog is out of step with apps/:\n- ${problems.join('\n- ')}`);

