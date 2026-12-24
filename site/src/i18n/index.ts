// Build-time i18n for the site: which locales are built, string lookup, localized
// catalog content, URLs per locale, and the gate that stops an incomplete or stale
// published locale from building.
//
// Preview builds: set SITE_PREVIEW_LOCALES to a comma list of tags (or `pseudo`
// for both Windows pseudo-locales) to build unpublished locales locally. Their
// pages carry a preview banner, and `npm run check` fails on them unless run with
// --allow-preview, so a preview build cannot pass the deploy gate.

import { apps, categories, type AppEntry, type Category } from '../data/apps';
import { faq, type Faq } from '../data/faq';
import { guides, localizeGuide, type Guide } from '../data/guides';
import { catalogProblems, isPseudo, locales, pseudoLocales, sourceLocale, type Locale } from '../data/locales';
import { releases } from '../data/releases';
import { absolute, href } from '../data/site';
import { audit, auditProblems, pseudo, sourceStrings, type TranslationFile } from './core';
import type { UiKey } from './ui';

export { sourceLocale, type Locale };

const files = import.meta.glob<TranslationFile>('./translations/*.json', { eager: true, import: 'default' });
const translations = new Map<string, TranslationFile>(Object.values(files).map((f) => [f.locale, f]));
const source = sourceStrings();

const requested = (process.env.SITE_PREVIEW_LOCALES ?? '')
  .split(',')
  .map((s) => s.trim())
  .filter(Boolean)
  .flatMap((s) => (s === 'pseudo' ? pseudoLocales.map((l) => l.tag) : [s]));
const known = [...locales, ...pseudoLocales];
const unknown = requested.filter((tag) => !known.some((l) => l.tag === tag));

{
  const problems = [...catalogProblems(apps.map((a) => a.path)), ...unknown.map((t) => `SITE_PREVIEW_LOCALES names unknown locale ${t}`)];
  for (const f of translations.values()) if (!known.some((l) => l.tag === f.locale)) problems.push(`translations/${f.locale}.json has no entry in locales.ts`);
  for (const l of locales.filter((l) => l.published && l !== sourceLocale)) {
    problems.push(...auditProblems(audit(translations.get(l.tag), source)).map((p) => `${l.tag}: ${p}`));
  }
  if (problems.length) throw new Error(`Site locales are not ready to build:\n- ${problems.join('\n- ')}`);
}

const previewTags = new Set(requested.filter((tag) => !locales.some((l) => l.tag === tag && l.published)));
export const isPreview = (l: Locale): boolean => previewTags.has(l.tag);

/** Every locale built in this run, source first, then by rank. */
export const builtLocales: readonly Locale[] = known.filter((l) => l.published || previewTags.has(l.tag)).sort((a, b) => (a.rank || 99) - (b.rank || 99));
/** Built locales other than en-US, which get /windows/<path>/ pages. */
export const otherLocales: readonly Locale[] = builtLocales.filter((l) => l !== sourceLocale);
export const localeByPath = (path: string): Locale | undefined => otherLocales.find((l) => l.path === path);

/** /windows-relative path for a page in a locale, such as `/de/port-doctor/`. */
export const localePath = (l: Locale, path = '/'): string => (l === sourceLocale ? path : `/${l.path}${path}`);
export const localeHref = (l: Locale, path = '/'): string => href(localePath(l, path));
export const localeAbsolute = (l: Locale, path = '/'): string => absolute(localePath(l, path));

const fill = (s: string, vars: Record<string, string | number>): string => s.replace(/\{([a-zA-Z]+)\}/g, (m, k) => (k in vars ? String(vars[k]) : m));

function lookup(l: Locale, key: string): string {
  const en = source[key];
  if (en === undefined) throw new Error(`Unknown string key ${key}`);
  if (l === sourceLocale) return en;
  if (isPseudo(l)) return pseudo(en);
  const text = translations.get(l.tag)?.strings[key]?.text;
  return text?.trim() ? text : en;
}

export interface Strings {
  /** Plain text with {placeholders} filled. */
  t(key: UiKey, vars?: Record<string, string | number>): string;
  /**
   * HTML: the string is escaped, its <em>/<strong> markup kept, and {placeholders}
   * replaced by `html` fragments (trusted, already escaped) or escaped `vars`.
   */
  rich(key: UiKey, html?: Record<string, string>, vars?: Record<string, string | number>): string;
  date(iso: string): string;
  number(n: number): string;
}

export const escapeHtml = (s: string): string => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

/** HTML for a guide string: escaped, with <em>/<strong> kept, `commands` as code and {placeholders} replaced by trusted `html`. */
export const richText = (text: string, html: Record<string, string> = {}): string =>
  escapeHtml(text)
    .replace(/&lt;(\/?)(em|strong)&gt;/g, '<$1$2>')
    .replace(/`([^`]+)`/g, '<code translate="no" dir="ltr">$1</code>')
    .replace(/\{([a-zA-Z]+)\}/g, (m, k) => (k in html ? html[k] : m));

export function strings(l: Locale): Strings {
  const intlTag = isPseudo(l) ? 'en-US' : l.tag;
  return {
    t: (key, vars = {}) => fill(lookup(l, `ui.${key}`), vars),
    rich: (key, html = {}, vars = {}) =>
      escapeHtml(lookup(l, `ui.${key}`))
        .replace(/&lt;(\/?)(em|strong)&gt;/g, '<$1$2>')
        .replace(/\{([a-zA-Z]+)\}/g, (m, k) => (k in html ? html[k] : k in vars ? escapeHtml(String(vars[k])) : m)),
    date: (iso) => new Intl.DateTimeFormat(intlTag, { dateStyle: 'long', timeZone: 'UTC' }).format(new Date(`${iso}T00:00:00Z`)),
    number: (n) => new Intl.NumberFormat(intlTag).format(n),
  };
}

/** Listed apps with a live Microsoft Store listing. */
export const releasedCount = apps.filter((a) => releases.has(a.id)).length;

export interface Content {
  readonly categories: readonly Category[];
  readonly apps: readonly AppEntry[];
  readonly faq: readonly Faq[];
  readonly guides: readonly Guide[];
}

/** The catalog and FAQ in a locale. Names, ids, paths and hues never change. */
export function content(l: Locale): Content {
  const s = (key: string) => lookup(l, key);
  const count = strings(l).number(apps.length);
  const released = strings(l).number(releasedCount);
  return {
    categories: categories.map((c) => ({ ...c, name: s(`category.${c.id}.name`), blurb: s(`category.${c.id}.blurb`) })),
    apps: apps.map((a) => {
      const p = `app.${a.id}`;
      return {
        ...a,
        phrase: s(`${p}.phrase`),
        tagline: s(`${p}.tagline`),
        summary: s(`${p}.summary`),
        audience: s(`${p}.audience`),
        today: a.today.map((_, i) => s(`${p}.today.${i}`)),
        never: a.never.map((_, i) => s(`${p}.never.${i}`)),
        evidence: a.evidence && { result: s(`${p}.evidence.result`), caveat: s(`${p}.evidence.caveat`) },
      };
    }),
    faq: faq.map((f) => ({ ...f, q: fill(s(`faq.${f.id}.q`), { count, released }), a: fill(s(`faq.${f.id}.a`), { count, released }) })),
    guides: guides.map((g) => localizeGuide(g, (key) => s(key))),
  };
}

export interface Alternate {
  readonly locale: Locale;
  readonly hreflang: string;
  readonly url: string;
}

/** hreflang alternates for a /windows-relative path (in en-US form), plus x-default. Empty when only one locale is built. */
export function alternates(path: string): Alternate[] {
  if (builtLocales.length < 2) return [];
  return [
    ...builtLocales.map((l) => ({ locale: l, hreflang: l.tag, url: localeAbsolute(l, path) })),
    { locale: sourceLocale, hreflang: 'x-default', url: localeAbsolute(sourceLocale, path) },
  ];
}
