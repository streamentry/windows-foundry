// The one list of site languages (AGENTS.md, "Site languages: top 60"). Routes,
// hreflang, sitemaps, JSON-LD and llms files are all generated from it.
//
// Ranking basis: a DRAFT order from public estimates of internet users by language,
// cross-checked against Windows display-language availability. It has not yet been
// re-checked against dated figures; do that, and record the sources and date here,
// before publishing the first batch.
//
// Imported by Node scripts with type stripping: keep this file free of imports,
// enums and other syntax that needs a TypeScript compile.

/** Who has checked the translation. `source` is en-US only. */
export type Review = 'source' | 'none' | 'machine' | 'human';

export interface Locale {
  /** BCP-47 tag used for hreflang, <html lang> and the translation file name. */
  readonly tag: string;
  /** URL segment under /windows/. Never change it once published; '' is the en-US root. */
  readonly path: string;
  /** Name of the language in itself, shown in the language switcher. */
  readonly name: string;
  /** English name, for reports. */
  readonly english: string;
  readonly dir: 'ltr' | 'rtl';
  /** Draft priority rank, 1 = en-US. */
  readonly rank: number;
  readonly review: Review;
  /** Built, listed in hreflang and sitemaps. The build fails if a published locale is incomplete or stale. */
  readonly published: boolean;
}

const L = (rank: number, tag: string, path: string, name: string, english: string, dir: 'ltr' | 'rtl' = 'ltr'): Locale => ({
  tag,
  path,
  name,
  english,
  dir,
  rank,
  review: 'none',
  published: false,
});

export const sourceLocale: Locale = { tag: 'en-US', path: '', name: 'English', english: 'English', dir: 'ltr', rank: 1, review: 'source', published: true };

export const locales: readonly Locale[] = [
  sourceLocale,
  L(2, 'zh-CN', 'zh-cn', '中文（简体）', 'Chinese (Simplified)'),
  L(3, 'es-MX', 'es-mx', 'Español (México)', 'Spanish (Latin America)'),
  L(4, 'hi-IN', 'hi', 'हिन्दी', 'Hindi'),
  L(5, 'ar-SA', 'ar', 'العربية', 'Arabic', 'rtl'),
  L(6, 'pt-BR', 'pt-br', 'Português (Brasil)', 'Portuguese (Brazil)'),
  L(7, 'id-ID', 'id', 'Bahasa Indonesia', 'Indonesian'),
  L(8, 'fr-FR', 'fr', 'Français', 'French'),
  L(9, 'ja-JP', 'ja', '日本語', 'Japanese'),
  L(10, 'ru-RU', 'ru', 'Русский', 'Russian'),
  L(11, 'de-DE', 'de', 'Deutsch', 'German'),
  L(12, 'es-ES', 'es-es', 'Español (España)', 'Spanish (Spain)'),
  L(13, 'bn-BD', 'bn', 'বাংলা', 'Bengali'),
  L(14, 'ko-KR', 'ko', '한국어', 'Korean'),
  L(15, 'tr-TR', 'tr', 'Türkçe', 'Turkish'),
  L(16, 'vi-VN', 'vi', 'Tiếng Việt', 'Vietnamese'),
  L(17, 'it-IT', 'it', 'Italiano', 'Italian'),
  L(18, 'fa-IR', 'fa', 'فارسی', 'Persian', 'rtl'),
  L(19, 'ur-PK', 'ur', 'اردو', 'Urdu', 'rtl'),
  L(20, 'pl-PL', 'pl', 'Polski', 'Polish'),
  L(21, 'th-TH', 'th', 'ไทย', 'Thai'),
  L(22, 'uk-UA', 'uk', 'Українська', 'Ukrainian'),
  L(23, 'nl-NL', 'nl', 'Nederlands', 'Dutch'),
  L(24, 'ms-MY', 'ms', 'Bahasa Melayu', 'Malay'),
  L(25, 'fil-PH', 'fil', 'Filipino', 'Filipino'),
  L(26, 'zh-TW', 'zh-tw', '中文（繁體）', 'Chinese (Traditional)'),
  L(27, 'ta-IN', 'ta', 'தமிழ்', 'Tamil'),
  L(28, 'te-IN', 'te', 'తెలుగు', 'Telugu'),
  L(29, 'mr-IN', 'mr', 'मराठी', 'Marathi'),
  L(30, 'sw-KE', 'sw', 'Kiswahili', 'Swahili'),
  L(31, 'ro-RO', 'ro', 'Română', 'Romanian'),
  L(32, 'hu-HU', 'hu', 'Magyar', 'Hungarian'),
  L(33, 'cs-CZ', 'cs', 'Čeština', 'Czech'),
  L(34, 'el-GR', 'el', 'Ελληνικά', 'Greek'),
  L(35, 'sv-SE', 'sv', 'Svenska', 'Swedish'),
  L(36, 'he-IL', 'he', 'עברית', 'Hebrew', 'rtl'),
  L(37, 'pt-PT', 'pt-pt', 'Português (Portugal)', 'Portuguese (Portugal)'),
  L(38, 'da-DK', 'da', 'Dansk', 'Danish'),
  L(39, 'fi-FI', 'fi', 'Suomi', 'Finnish'),
  L(40, 'nb-NO', 'nb', 'Norsk bokmål', 'Norwegian Bokmål'),
  L(41, 'sk-SK', 'sk', 'Slovenčina', 'Slovak'),
  L(42, 'bg-BG', 'bg', 'Български', 'Bulgarian'),
  L(43, 'hr-HR', 'hr', 'Hrvatski', 'Croatian'),
  L(44, 'sr-Latn-RS', 'sr-latn', 'Srpski (latinica)', 'Serbian (Latin)'),
  L(45, 'gu-IN', 'gu', 'ગુજરાતી', 'Gujarati'),
  L(46, 'kn-IN', 'kn', 'ಕನ್ನಡ', 'Kannada'),
  L(47, 'ml-IN', 'ml', 'മലയാളം', 'Malayalam'),
  L(48, 'pa-IN', 'pa', 'ਪੰਜਾਬੀ', 'Punjabi'),
  L(49, 'ca-ES', 'ca', 'Català', 'Catalan'),
  L(50, 'lt-LT', 'lt', 'Lietuvių', 'Lithuanian'),
  L(51, 'lv-LV', 'lv', 'Latviešu', 'Latvian'),
  L(52, 'et-EE', 'et', 'Eesti', 'Estonian'),
  L(53, 'sl-SI', 'sl', 'Slovenščina', 'Slovenian'),
  L(54, 'az-Latn-AZ', 'az', 'Azərbaycan', 'Azerbaijani'),
  L(55, 'kk-KZ', 'kk', 'Қазақ тілі', 'Kazakh'),
  L(56, 'uz-Latn-UZ', 'uz', 'Oʻzbek', 'Uzbek'),
  L(57, 'ne-NP', 'ne', 'नेपाली', 'Nepali'),
  L(58, 'si-LK', 'si', 'සිංහල', 'Sinhala'),
  L(59, 'am-ET', 'am', 'አማርኛ', 'Amharic'),
  L(60, 'km-KH', 'km', 'ខ្មែរ', 'Khmer'),
];

/**
 * Windows pseudo-locales, for testing layout, text expansion and right-to-left
 * mirroring without real translations. Built only in preview builds; never published.
 */
export const pseudoLocales: readonly Locale[] = [
  { tag: 'qps-ploc', path: 'qps-ploc', name: '[Ƥşèúδô]', english: 'Pseudo (expanded)', dir: 'ltr', rank: 0, review: 'none', published: false },
  { tag: 'qps-plocm', path: 'qps-plocm', name: '[Ƥşèúδô ɱïřřôř]', english: 'Pseudo (mirrored)', dir: 'rtl', rank: 0, review: 'none', published: false },
];

export const isPseudo = (l: Locale): boolean => l.tag.startsWith('qps-');

/** og:locale value, such as de_DE. Facebook expects ar_AR for Arabic. */
export const ogLocale = (l: Locale): string => {
  if (l.tag.startsWith('ar')) return 'ar_AR';
  const parts = l.tag.split('-');
  const region = parts.find((p, i) => i > 0 && /^[A-Z]{2}$/.test(p));
  return region ? `${parts[0]}_${region}` : parts[0];
};

/** Catalog problems: duplicates, bad paths, wrong count. Empty when valid. */
export function catalogProblems(appPaths: readonly string[] = []): string[] {
  const problems: string[] = [];
  const all = [...locales, ...pseudoLocales];
  const dup = (key: (l: Locale) => string, what: string) => {
    const seen = new Set<string>();
    for (const l of all) {
      const k = key(l).toLowerCase();
      if (seen.has(k)) problems.push(`duplicate locale ${what} ${key(l)}`);
      seen.add(k);
    }
  };
  dup((l) => l.tag, 'tag');
  dup((l) => l.path, 'path');
  if (locales.length !== 60) problems.push(`expected 60 site locales, found ${locales.length}`);
  if (locales.filter((l) => l.review === 'source').length !== 1) problems.push('exactly one source locale is required');
  const pages = ['privacy', 'guides'];
  for (const p of appPaths) if (pages.includes(p)) problems.push(`app path "${p}" collides with the site page /${p}/`);
  const reserved = new Set(['icons', 'llms.txt', 'llms-full.txt', 'sitemap.xml', '404', 'favicon.svg', ...pages, ...appPaths]);
  for (const l of all) {
    if (l === sourceLocale) continue;
    if (!/^[a-z]{2,3}(-[a-z0-9]{2,8})*$/.test(l.path)) problems.push(`${l.tag}: path "${l.path}" must be lowercase letters, digits and hyphens`);
    if (reserved.has(l.path)) problems.push(`${l.tag}: path "${l.path}" collides with an app page or site file`);
    if (l.published && isPseudo(l)) problems.push(`${l.tag}: pseudo-locales are never published`);
  }
  return problems;
}
