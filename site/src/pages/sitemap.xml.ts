import type { APIRoute } from 'astro';
import { apps } from '../data/apps';
import { absolute, factsCheckedOn } from '../data/site';

export const GET: APIRoute = () => {
  const paths = ['/', ...apps.map((a) => `/${a.path}/`)];
  const urls = paths.map((p) => `  <url><loc>${absolute(p)}</loc><lastmod>${factsCheckedOn}</lastmod></url>`).join('\n');
  return new Response(`<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${urls}\n</urlset>\n`, {
    headers: { 'Content-Type': 'application/xml; charset=utf-8' },
  });
};
