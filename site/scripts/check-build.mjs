// Post-build gate for dist/: every page has the SEO basics, valid JSON-LD, internal
// links that resolve, and a Store link on every released app's page and on no other app's.
// Every guide is listed in the sitemap and llms.txt, linked both ways with its app and with that app's other guides, backed by a record in
// the app's PRODUCT.md, and shows its commands intact.
// For each language: the right lang and dir, reciprocal hreflang with x-default,
// title and description lengths, no English left in a translated page, and llms files.
//
// Usage: node --experimental-strip-types scripts/check-build.mjs [--allow-preview]
// A preview build (SITE_PREVIEW_LOCALES) fails unless --allow-preview is passed, so
// it can never pass the deploy gate.
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { join, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { apps } from '../src/data/apps.ts';
import { guides } from '../src/data/guides.ts';
import { releases } from '../src/data/releases.ts';
import { locales, pseudoLocales, sourceLocale } from '../src/data/locales.ts';

const dist = fileURLToPath(new URL('../dist/', import.meta.url));
const base = '/windows';
const origin = 'https://runlumi.app';
const allowPreview = process.argv.includes('--allow-preview');
const errors = [];
const warnings = [];

// Hard limits fail the build; soft limits are where search results usually truncate.
// Width counts East Asian wide characters double, which approximates rendered width.
const limits = { title: { soft: 70, hard: 100 }, description: { soft: 160, hard: 230 } };
const width = (s) => [...s].reduce((n, ch) => n + (/[\u1100-\u115F\u2E80-\uA4CF\uAC00-\uD7A3\uF900-\uFAFF\uFE30-\uFE4F\uFF00-\uFF60\uFFE0-\uFFE6]/u.test(ch) ? 2 : 1), 0);
const decode = (s) => s.replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&amp;/g, '&');

const walk = (dir) => readdirSync(dir).flatMap((f) => (statSync(join(dir, f)).isDirectory() ? walk(join(dir, f)) : [join(dir, f)]));
const files = walk(dist);
const pages = files.filter((f) => f.endsWith('.html'));
const resolves = (path) => {
  const p = join(dist, decodeURIComponent(path.split('#')[0].split('?')[0]));
  return existsSync(p) && (statSync(p).isFile() || existsSync(join(p, 'index.html')));
};
const urlOf = (rel) => `${origin}/${rel.split(sep).join('/').replace(/index\.html$/, '')}`;

const all = [...locales, ...pseudoLocales];
/** The locale a /windows/... page belongs to, from its first path segment. */
const localeOf = (rel) => {
  const parts = rel.split(sep);
  return (parts[0] === 'windows' && all.find((l) => l !== sourceLocale && l.path === parts[1])) || sourceLocale;
};
const isPseudo = (l) => l.tag.startsWith('qps-');

/** Visible text runs of a page body, for comparing a translation with its English page. */
const textRuns = (html) =>
  (html.split(/<main[\s>]/)[1] ?? '')
    .replace(/<script[\s\S]*?<\/script>/g, '')
    // Product names are marked translate="no" and stay in English by design.
    .replace(/<(\w+)[^>]*\stranslate="no"[^>]*>[\s\S]*?<\/\1>/g, '')
    .split(/<[^>]+>/)
    .map((t) => decode(t).replace(/\s+/g, ' ').trim())
    .filter((t) => t.length >= 25 && /[A-Za-z]{3,}\s+[A-Za-z]{3,}/.test(t));

const alternatesByUrl = new Map();
const htmlByUrl = new Map();
let previewPages = 0;

for (const file of pages) {
  const html = readFileSync(file, 'utf8');
  const rel = file.slice(dist.length);
  const locale = localeOf(rel);
  const need = (re, what) => re.test(html) || errors.push(`${rel}: missing ${what}`);
  if (!html.includes('landing-analytics.js')) errors.push(`${rel}: missing sitewide Google Analytics tag`);
  if (!/<main[\s\S]*class="analytics-disclosure"[\s\S]*<\/main>/.test(html)) errors.push(`${rel}: missing analytics disclosure inside main`);
  need(/<title>[^<]{10,}<\/title>/, 'title');
  need(/<meta name="description" content="[^"]{50,}"/, 'description of 50+ characters');
  const noindex = /<meta name="robots" content="noindex/.test(html);
  if (!noindex) need(/<link rel="canonical" href="https:\/\/runlumi\.app\/windows\//, 'canonical under /windows/');
  if (!html.includes(`<html lang="${locale.tag}" dir="${locale.dir}">`)) errors.push(`${rel}: expected <html lang="${locale.tag}" dir="${locale.dir}">`);
  need(/<h1[\s>]/, 'h1');
  if ((html.match(/<h1[\s>]/g) ?? []).length > 1) errors.push(`${rel}: more than one h1`);
  for (const m of html.matchAll(/<script type="application\/ld\+json">(.*?)<\/script>/gs)) {
    try {
      const graph = JSON.parse(m[1])['@graph'] ?? [];
      const page = graph.find((n) => n['@id']?.endsWith('#webpage'));
      if (page && page.inLanguage !== locale.tag) errors.push(`${rel}: JSON-LD inLanguage is ${page.inLanguage}, expected ${locale.tag}`);
    } catch (e) {
      errors.push(`${rel}: invalid JSON-LD (${e.message})`);
    }
  }
  if (/download now|get it from microsoft|winget install/i.test(html)) errors.push(`${rel}: claims a download that does not exist`);
  // A Store link needs a Live row in docs/STORE_RELEASE_TRACKER.md, and belongs on that app's page only.
  const pageApp = apps.find((a) => rel.split(sep).at(-2) === a.path);
  const storeUrl = pageApp && releases.get(pageApp.id)?.url;
  const storeLinks = html.match(/https?:\/\/apps\.microsoft\.com[^"'<\s]*/g) ?? [];
  if (storeLinks.some((u) => u !== storeUrl)) errors.push(`${rel}: links a Store listing the tracker does not record as live for this page`);
  if (storeUrl && !html.includes(`href="${storeUrl}"`)) errors.push(`${rel}: released app has no Store link`);
  for (const [, url] of html.matchAll(/(?:href|src)="([^"]+)"/g)) {
    const local = url.startsWith(origin + base) ? url.slice(origin.length) : url;
    if (local.startsWith(base) && !resolves(local)) errors.push(`${rel}: broken link ${url}`);
  }
  if (html.includes('data-preview-banner')) previewPages++;

  if (!noindex && !isPseudo(locale)) {
    for (const [what, re] of [['title', /<title>([^<]*)<\/title>/], ['description', /<meta name="description" content="([^"]*)"/]]) {
      const text = decode(html.match(re)?.[1] ?? '');
      const w = width(text);
      if (w > limits[what].hard) errors.push(`${rel}: ${what} is ${w} wide, limit ${limits[what].hard}`);
      else if (w > limits[what].soft) warnings.push(`${rel}: ${what} is ${w} wide; results usually truncate after ${limits[what].soft}`);
    }
  }
  if (!noindex) {
    const url = urlOf(rel);
    htmlByUrl.set(url, { rel, html, locale });
    const alts = new Map([...html.matchAll(/<link rel="alternate" hreflang="([^"]+)" href="([^"]+)"/g)].map((m) => [m[1], m[2]]));
    alternatesByUrl.set(url, alts);
  }
}

// hreflang: when a page has alternates, they must include itself and x-default,
// every target must exist, and every target must link back.
for (const [url, alts] of alternatesByUrl) {
  if (alts.size === 0) continue;
  const { rel, locale } = htmlByUrl.get(url);
  if (alts.get(locale.tag) !== url) errors.push(`${rel}: hreflang ${locale.tag} must point to the page itself`);
  if (!alts.has('x-default')) errors.push(`${rel}: hreflang has no x-default`);
  for (const [lang, target] of alts) {
    if (lang === 'x-default') continue;
    const back = alternatesByUrl.get(target);
    if (!back) errors.push(`${rel}: hreflang ${lang} points to ${target}, which is not a built page`);
    else if (back.get(locale.tag) !== url) errors.push(`${rel}: ${target} does not link back with hreflang ${locale.tag}`);
  }
}

// Translated pages must not carry English sentences their English page also has.
for (const [url, { rel, html, locale }] of htmlByUrl) {
  if (locale === sourceLocale) continue;
  const enUrl = url.replace(`${base}/${locale.path}/`, `${base}/`);
  const en = htmlByUrl.get(enUrl);
  if (!en) {
    errors.push(`${rel}: no English page at ${enUrl}`);
    continue;
  }
  const english = new Set(textRuns(en.html));
  const left = [...new Set(textRuns(html).filter((t) => english.has(t)))];
  const report = allowPreview && !isPseudo(locale) ? warnings : errors;
  for (const t of left.slice(0, 5)) report.push(`${rel}: English text left untranslated: "${t.slice(0, 80)}"`);
}

const sitemap = readFileSync(join(dist, 'windows/sitemap.xml'), 'utf8');
for (const [, loc] of sitemap.matchAll(/(?:<loc>|hreflang="[^"]+" href=")([^<"]+)/g)) {
  if (!resolves(loc.slice(origin.length))) errors.push(`sitemap: ${loc} does not resolve`);
}
const built = new Set([...htmlByUrl.values()].map((p) => p.locale));

// A guide nobody links to is not found, and a damaged command is worse than none.
for (const l of built) {
  const prefix = l === sourceLocale ? base : `${base}/${l.path}`;
  const page = (path) => htmlByUrl.get(`${origin}${prefix}${path}`)?.html ?? '';
  const llmsFile = join(dist, prefix, 'llms.txt');
  const llms = existsSync(llmsFile) ? readFileSync(llmsFile, 'utf8') : '';
  for (const g of guides) {
    const path = `/guides/${g.path}/`;
    const url = `${origin}${prefix}${path}`;
    const app = apps.find((a) => a.id === g.appId);
    const html = page(path);
    if (!app) errors.push(`guide ${g.id}: app ${g.appId} is not listed`);
    const product = fileURLToPath(new URL(`../../apps/${g.appId}/PRODUCT.md`, import.meta.url));
    if (l === sourceLocale && !(existsSync(product) && readFileSync(product, 'utf8').includes(`/windows${path}`))) errors.push(`guide ${g.id}: its measurements are not recorded in apps/${g.appId}/PRODUCT.md`);
    if (!html) {
      errors.push(`guide ${g.id}: no page at ${url}`);
      continue;
    }
    if (!sitemap.includes(`<loc>${url}</loc>`)) errors.push(`guide ${g.id}: ${url} is not in the sitemap`);
    if (!llms.includes(url)) errors.push(`guide ${g.id}: ${url} is not in llms.txt`);
    if (!page('/').includes(`href="${prefix}${path}"`)) errors.push(`guide ${g.id}: not linked from ${prefix}/`);
    if (app && !page(`/${app.path}/`).includes(`href="${prefix}${path}"`)) errors.push(`guide ${g.id}: not linked from the ${app.name} page`);
    if (app && !html.includes(`href="${prefix}/${app.path}/"`)) errors.push(`guide ${g.id}: does not link its app`);
    for (const o of guides) if (o.appId === g.appId && o.id !== g.id && !html.includes(`href="${prefix}/guides/${o.path}/"`)) errors.push(`guide ${g.id}: does not link the related guide ${o.id}`);
    const text = decode(html);
    for (const b of g.sections.flatMap((s) => s.blocks)) if (b.kind === 'code' && !text.includes(`>${b.code}</code>`)) errors.push(`guide ${g.id}: command changed on the page: ${b.code.split('\n')[0]}`);
  }
}
for (const l of built) {
  const dir = l === sourceLocale ? 'windows' : `windows/${l.path}`;
  for (const f of ['llms.txt', 'llms-full.txt']) if (!existsSync(join(dist, dir, f))) errors.push(`missing ${dir}/${f}`);
}
for (const f of ['404.html', 'windows/404.html']) {
  if (!existsSync(join(dist, f))) errors.push(`missing ${f}`);
}
if (previewPages && !allowPreview) errors.push(`${previewPages} page(s) are from a preview build (SITE_PREVIEW_LOCALES); rebuild without it before deploying`);

const unique = [...new Set(warnings)];
if (unique.length) console.warn(`check-build: ${unique.length} warning(s)\n- ${unique.slice(0, 40).join('\n- ')}${unique.length > 40 ? `\n- …and ${unique.length - 40} more` : ''}`);
if (errors.length) {
  console.error(`check-build: ${errors.length} problem(s)\n- ${errors.join('\n- ')}`);
  process.exit(1);
}
console.log(`check-build: ${pages.length} pages in ${built.size} language(s), ${sitemap.match(/<loc>/g).length} sitemap URLs, all checks passed`);
