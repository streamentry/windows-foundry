// Post-build gate for dist/: every page has the SEO basics, valid JSON-LD, internal
// links that resolve, and no download or store claim while nothing is released.
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';

const dist = new URL('../dist/', import.meta.url).pathname;
const base = '/windows';
const origin = 'https://runlumi.app';
const errors = [];

const walk = (dir) => readdirSync(dir).flatMap((f) => (statSync(join(dir, f)).isDirectory() ? walk(join(dir, f)) : [join(dir, f)]));
const files = walk(dist);
const pages = files.filter((f) => f.endsWith('.html'));
const resolves = (path) => {
  const p = join(dist, decodeURIComponent(path.split('#')[0].split('?')[0]));
  return existsSync(p) && (statSync(p).isFile() || existsSync(join(p, 'index.html')));
};

for (const file of pages) {
  const html = readFileSync(file, 'utf8');
  const rel = file.slice(dist.length);
  const need = (re, what) => re.test(html) || errors.push(`${rel}: missing ${what}`);
  need(/<title>[^<]{10,}<\/title>/, 'title');
  need(/<meta name="description" content="[^"]{50,}"/, 'description of 50+ characters');
  const noindex = /<meta name="robots" content="noindex/.test(html);
  if (!noindex) need(/<link rel="canonical" href="https:\/\/runlumi\.app\/windows\//, 'canonical under /windows/');
  need(/<html lang="en">/, 'lang');
  need(/<h1[\s>]/, 'h1');
  if ((html.match(/<h1[\s>]/g) ?? []).length > 1) errors.push(`${rel}: more than one h1`);
  for (const m of html.matchAll(/<script type="application\/ld\+json">(.*?)<\/script>/gs)) {
    try {
      JSON.parse(m[1]);
    } catch (e) {
      errors.push(`${rel}: invalid JSON-LD (${e.message})`);
    }
  }
  if (/download now|get it from microsoft|apps\.microsoft\.com|winget install/i.test(html)) errors.push(`${rel}: claims a download that does not exist`);
  for (const [, url] of html.matchAll(/(?:href|src)="([^"]+)"/g)) {
    const local = url.startsWith(origin + base) ? url.slice(origin.length) : url;
    if (local.startsWith(base) && !resolves(local)) errors.push(`${rel}: broken link ${url}`);
  }
}

const sitemap = readFileSync(join(dist, 'windows/sitemap.xml'), 'utf8');
for (const [, loc] of sitemap.matchAll(/<loc>([^<]+)<\/loc>/g)) {
  if (!resolves(loc.slice(origin.length))) errors.push(`sitemap: ${loc} does not resolve`);
}
for (const f of ['windows/llms.txt', 'windows/llms-full.txt', '404.html', 'windows/404.html']) {
  if (!existsSync(join(dist, f))) errors.push(`missing ${f}`);
}

if (errors.length) {
  console.error(`check-build: ${errors.length} problem(s)\n- ${errors.join('\n- ')}`);
  process.exit(1);
}
console.log(`check-build: ${pages.length} pages, ${sitemap.match(/<loc>/g).length} sitemap URLs, all checks passed`);
