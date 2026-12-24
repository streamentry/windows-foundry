// Translation core shared by the Astro build and scripts/i18n.mjs: the flat
// en-US source map, the translation file format, the audit that gates
// publishing, and the pseudo-locale transform.
//
// Imported by Node scripts with type stripping: use explicit .ts imports and no
// syntax that needs a TypeScript compile.

import { apps, categories } from '../data/apps.ts';
import { faq } from '../data/faq.ts';
import { guides, localizeGuide } from '../data/guides.ts';
import { ui } from './ui.ts';

/** One translated string. `en` is the English it was translated from, so edits to the source show up as stale. */
export interface Entry {
  en: string;
  text: string;
  /** Set when the translation is intentionally identical to English, such as a proper noun. */
  same?: boolean;
}

export interface TranslationFile {
  locale: string;
  strings: Record<string, Entry>;
}

/** Every translatable en-US string on the site, by key. */
export function sourceStrings(): Record<string, string> {
  const s: Record<string, string> = {};
  for (const [k, v] of Object.entries(ui)) s[`ui.${k}`] = v;
  for (const f of faq) {
    s[`faq.${f.id}.q`] = f.q;
    s[`faq.${f.id}.a`] = f.a;
  }
  for (const c of categories) {
    s[`category.${c.id}.name`] = c.name;
    s[`category.${c.id}.blurb`] = c.blurb;
  }
  for (const a of apps) {
    const p = `app.${a.id}`;
    s[`${p}.phrase`] = a.phrase;
    s[`${p}.tagline`] = a.tagline;
    s[`${p}.summary`] = a.summary;
    s[`${p}.audience`] = a.audience;
    a.today.forEach((t, i) => (s[`${p}.today.${i}`] = t));
    a.never.forEach((t, i) => (s[`${p}.never.${i}`] = t));
    if (a.evidence) {
      s[`${p}.evidence.result`] = a.evidence.result;
      s[`${p}.evidence.caveat`] = a.evidence.caveat;
    }
  }
  for (const g of guides) localizeGuide(g, (key, en) => (s[key] = en));
  return s;
}

/** Placeholders, `commands` and allowed markup in a string, sorted, for comparison. */
export const tokens = (s: string): string[] => [...s.matchAll(/\{[a-zA-Z]+\}|`[^`]+`|<\/?(?:em|strong)>/g)].map((m) => m[0]).sort();

export interface Audit {
  readonly total: number;
  readonly done: number;
  readonly missing: string[];
  readonly stale: string[];
  readonly extra: string[];
  readonly badTokens: string[];
  readonly untranslated: string[];
}

/** Compares a translation file with the current source. A locale may be published only when every list is empty. */
export function audit(file: TranslationFile | undefined, source: Record<string, string> = sourceStrings()): Audit {
  const strings = file?.strings ?? {};
  const missing: string[] = [];
  const stale: string[] = [];
  const badTokens: string[] = [];
  const untranslated: string[] = [];
  let done = 0;
  for (const [key, en] of Object.entries(source)) {
    const e = strings[key];
    if (!e || !e.text?.trim()) {
      missing.push(key);
      continue;
    }
    if (e.en !== en) stale.push(key);
    if (tokens(e.text).join() !== tokens(en).join()) badTokens.push(key);
    // Identical text with real words in it is most likely English left behind.
    if (e.text.trim() === en.trim() && !e.same && /[A-Za-z]{3,}.*\s.*[A-Za-z]{3,}/.test(en)) untranslated.push(key);
    if (e.en === en) done++;
  }
  const extra = Object.keys(strings).filter((k) => !(k in source));
  return { total: Object.keys(source).length, done, missing, stale, extra, badTokens, untranslated };
}

export const auditProblems = (a: Audit): string[] => [
  ...a.missing.map((k) => `missing ${k}`),
  ...a.stale.map((k) => `stale ${k} (English changed since it was translated)`),
  ...a.badTokens.map((k) => `placeholder or markup mismatch in ${k}`),
  ...a.untranslated.map((k) => `untranslated ${k} (identical to English; set "same": true if intended)`),
  ...a.extra.map((k) => `unknown key ${k} (run npm run i18n -- sync)`),
];

const accents: Record<string, string> = {
  a: 'á', b: 'ƀ', c: 'ç', d: 'δ', e: 'é', f: 'ƒ', g: 'ĝ', h: 'ĥ', i: 'í', j: 'ĵ', k: 'ķ', l: 'ļ', m: 'ɱ',
  n: 'ñ', o: 'ö', p: 'þ', q: 'ǫ', r: 'ŕ', s: 'š', t: 'ţ', u: 'ü', v: 'ṽ', w: 'ŵ', x: 'ẋ', y: 'ý', z: 'ž',
  A: 'Á', B: 'Ɓ', C: 'Ç', D: 'Ð', E: 'É', F: 'Ƒ', G: 'Ĝ', H: 'Ĥ', I: 'Í', J: 'Ĵ', K: 'Ķ', L: 'Ļ', M: 'Ṁ',
  N: 'Ñ', O: 'Ö', P: 'Þ', Q: 'Ǫ', R: 'Ŕ', S: 'Š', T: 'Ţ', U: 'Ü', V: 'Ṽ', W: 'Ŵ', X: 'Ẋ', Y: 'Ý', Z: 'Ž',
};

/**
 * Windows-style pseudo-localization: accents every letter, keeps placeholders and
 * markup, and pads by about 40% so clipping and hard-coded English show up.
 */
export function pseudo(s: string): string {
  const out = s
    .split(/(\{[a-zA-Z]+\}|`[^`]+`|<\/?(?:em|strong)>)/)
    .map((part, i) => (i % 2 ? part : part.replace(/[A-Za-z]/g, (ch) => accents[ch] ?? ch)))
    .join('');
  const pad = Math.max(1, Math.ceil(s.length * 0.4 / 4));
  return `[${out} ${Array.from({ length: pad }, () => '!!!').join(' ')}]`;
}
