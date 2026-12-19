// Translation workflow for the site.
//
//   npm run i18n -- status              coverage of every locale in src/data/locales.ts
//   npm run i18n -- sync <tag> [<tag>]  create or update src/i18n/translations/<tag>.json:
//                                       adds new keys (empty text, English in "en"),
//                                       drops removed keys, keeps existing translations.
//                                       Stale entries keep their old "en" until a translator
//                                       updates both "en" and "text".
//   npm run i18n -- sync all            the same for all 59 non-source locales
//   npm run i18n -- check <tag>         list everything blocking <tag> from publishing
//
// Machine drafts are welcome: fill "text", set the locale's review to 'machine' in
// locales.ts, and preview with SITE_PREVIEW_LOCALES=<tag> npm run build.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { locales, sourceLocale } from '../src/data/locales.ts';
import { audit, auditProblems, sourceStrings } from '../src/i18n/core.ts';

const dir = fileURLToPath(new URL('../src/i18n/translations/', import.meta.url));
const fileFor = (tag) => `${dir}${tag}.json`;
const read = (tag) => (existsSync(fileFor(tag)) ? JSON.parse(readFileSync(fileFor(tag), 'utf8')) : undefined);
const source = sourceStrings();
const targets = locales.filter((l) => l !== sourceLocale);

const resolve = (args) => {
  if (args.includes('all')) return targets;
  const found = args.map((tag) => [tag, targets.find((l) => l.tag.toLowerCase() === tag.toLowerCase())]);
  const unknown = found.filter(([, l]) => !l).map(([t]) => t);
  if (unknown.length || !found.length) {
    console.error(`Unknown or missing locale: ${unknown.join(', ') || '(none)'}. Use a tag from src/data/locales.ts or "all".`);
    process.exit(2);
  }
  return found.map(([, l]) => l);
};

const [cmd = 'status', ...args] = process.argv.slice(2);

if (cmd === 'status') {
  const rows = targets.map((l) => {
    const a = audit(read(l.tag), source);
    return { rank: l.rank, tag: l.tag, language: l.english, published: l.published ? 'yes' : '', review: l.review, done: `${a.done}/${a.total}`, missing: a.missing.length, stale: a.stale.length, problems: auditProblems(a).length };
  });
  console.table(rows);
  console.log(`${Object.keys(source).length} source strings. ${rows.filter((r) => r.published).length + 1} of ${locales.length} locales published.`);
} else if (cmd === 'sync') {
  mkdirSync(dir, { recursive: true });
  for (const l of resolve(args)) {
    const old = read(l.tag)?.strings ?? {};
    const strings = {};
    for (const [key, en] of Object.entries(source)) strings[key] = old[key] ?? { en, text: '' };
    writeFileSync(fileFor(l.tag), `${JSON.stringify({ locale: l.tag, strings }, null, 2)}\n`);
    const a = audit({ locale: l.tag, strings }, source);
    console.log(`${l.tag}: ${a.done}/${a.total} translated, ${a.missing.length} missing, ${a.stale.length} stale, ${Object.keys(old).length - Object.keys(old).filter((k) => k in source).length} removed`);
  }
} else if (cmd === 'check') {
  let failed = false;
  for (const l of resolve(args)) {
    const problems = auditProblems(audit(read(l.tag), source));
    console.log(problems.length ? `${l.tag}: ${problems.length} problem(s)\n- ${problems.join('\n- ')}` : `${l.tag}: ready to publish`);
    failed ||= problems.length > 0;
  }
  process.exit(failed ? 1 : 0);
} else {
  console.error('Usage: npm run i18n -- status | sync <tag...|all> | check <tag...|all>');
  process.exit(2);
}
