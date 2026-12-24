// llms.txt and llms-full.txt for one locale, built from the same catalog and FAQ
// as the pages. The en-US root llms.txt also lists every other built language.

import { releases } from '../data/releases';
import { factsCheckedOn, parentName, repoUrl, siteName } from '../data/site';
import { builtLocales, content, localeAbsolute, releasedCount, sourceLocale, strings, type Locale } from './index';

export function llmsTxt(locale: Locale): string {
  const s = strings(locale);
  const { apps, categories, faq, guides } = content(locale);
  const url = (p: string) => localeAbsolute(locale, p);
  const sections = categories
    .map((c) => {
      const lines = apps.filter((a) => a.category === c.id).map((a) => `- [${a.name}](${url(`/${a.path}/`)}): ${a.tagline}${releases.has(a.id) ? ` ${s.t('llms.store')}: ${releases.get(a.id)!.url}` : ''}`);
      return `## ${c.name}\n\n${lines.join('\n')}`;
    })
    .join('\n\n');
  const facts = (['factStatus', 'factPlatform', 'factOffline', 'factMeasured', 'factSafety', 'factBar', 'factSource'] as const)
    .map((k) => `- ${s.t(`llms.${k}`, { count: s.number(apps.length), released: s.number(releasedCount), repoUrl })}`)
    .join('\n');
  const others = builtLocales.filter((l) => l !== locale);
  const languages =
    locale === sourceLocale && others.length
      ? `\n## ${s.t('llms.languages')}\n\n${others.map((l) => `- [${l.name}](${localeAbsolute(l, '/llms.txt')}): ${l.english}, ${l.tag}`).join('\n')}\n`
      : '';
  return `# ${siteName}

> ${s.t('site.tagline')} ${s.t('llms.checked', { parent: parentName, date: factsCheckedOn })}

${s.t('llms.factsIntro')}
${facts}

${sections}

## ${s.t('guide.listHeading')}

${guides.map((g) => `- [${g.title}](${url(`/guides/${g.path}/`)}): ${g.description}`).join('\n')}

## ${s.t('home.faqHeading')}

${faq.map((f) => `### ${f.q}\n\n${f.a}`).join('\n\n')}

## ${s.t('llms.more')}

- [${s.t('llms.fullLinkText')}](${url('/llms-full.txt')}): ${s.t('llms.fullLink')}
${languages}`;
}

export function llmsFullTxt(locale: Locale): string {
  const s = strings(locale);
  const { apps, categories } = content(locale);
  const body = apps
    .map((a) => {
      const cat = categories.find((c) => c.id === a.category)?.name ?? '';
      const evidence = a.evidence ? `\n${s.t('llms.measured')}: ${a.evidence.result}\n${s.t('llms.caveat')}: ${a.evidence.caveat}\n` : '';
      return `## ${a.name}

${s.t('llms.url')}: ${localeAbsolute(locale, `/${a.path}/`)}
${s.t('llms.category')}: ${cat}
${releases.has(a.id) ? `${s.t('llms.statusReleased')}\n${s.t('llms.store')}: ${releases.get(a.id)!.url}` : s.t('llms.status')}
${s.t('llms.for')}: ${a.audience}
${s.t('llms.notes')}: ${repoUrl}/blob/main/apps/${a.id}/PRODUCT.md

${a.summary}

${s.t('llms.today')}
${a.today.map((t) => `- ${t}`).join('\n')}

${s.t('llms.never')}
${a.never.map((t) => `- ${t}`).join('\n')}
${evidence}`;
    })
    .join('\n');
  return `# ${s.t('llms.fullTitle', { siteName })}\n\n${s.t('llms.fullIntro', { repoUrl, date: factsCheckedOn })}\n\n${body}`;
}
