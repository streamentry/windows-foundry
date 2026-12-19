// Copies each listed app's reviewed vector icon from apps/<slug>/assets/ into
// public/icons/<slug>.svg so the site never keeps a second, drifting copy.
import { copyFileSync, existsSync, mkdirSync, readFileSync } from 'node:fs';

const root = new URL('../../', import.meta.url);
const out = new URL('../public/icons/', import.meta.url);
const catalog = readFileSync(new URL('../src/data/apps.ts', import.meta.url), 'utf8');
const slugs = [...catalog.matchAll(/^\s+id: '([a-z0-9-]+)',\r?$/gm)].map((m) => m[1]);
if (slugs.length === 0) throw new Error('copy-icons: no app ids found in src/data/apps.ts');

mkdirSync(out, { recursive: true });
for (const slug of slugs) {
  for (const [from, to] of [['icon.svg', `${slug}.svg`], ['icon-256.png', `${slug}.png`]]) {
    const src = new URL(`apps/${slug}/assets/${from}`, root);
    if (!existsSync(src)) throw new Error(`copy-icons: missing ${src.pathname}`);
    copyFileSync(src, new URL(to, out));
  }
}
console.log(`copy-icons: ${slugs.length} apps`);
