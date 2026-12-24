import type { APIRoute } from 'astro';
import { apps } from '../data/apps';
import { guides } from '../data/guides';
import { alternates, builtLocales, localeAbsolute } from '../i18n';

// Every built locale's pages, each with its xhtml:link alternates so search engines
// can pair the language versions even where a page's own tags are not crawled.
export const GET: APIRoute = () => {
  const paths = ['/', '/privacy/', ...apps.map((a) => `/${a.path}/`), ...guides.map((g) => `/guides/${g.path}/`)];
  const urls = builtLocales
    .flatMap((l) =>
      paths.map((p) => {
        const links = alternates(p).map((a) => `\n    <xhtml:link rel="alternate" hreflang="${a.hreflang}" href="${a.url}"/>`).join('');
        return `  <url><loc>${localeAbsolute(l, p)}</loc>${links}${links ? '\n  ' : ''}</url>`;
      }),
    )
    .join('\n');
  return new Response(
    `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:xhtml="http://www.w3.org/1999/xhtml">\n${urls}\n</urlset>\n`,
    { headers: { 'Content-Type': 'application/xml; charset=utf-8' } },
  );
};
