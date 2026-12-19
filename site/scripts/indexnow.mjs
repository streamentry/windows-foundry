// Tells IndexNow engines (Bing, Yandex, Seznam, Naver and others) which pages changed after a deploy.
// The key is public by design: engines verify it by fetching keyLocation from this site.
import { readdirSync, readFileSync } from 'node:fs';

const publicDir = new URL('../public/', import.meta.url);
const keyFile = readdirSync(publicDir).find((f) => /^[a-f0-9]{32}\.txt$/.test(f));
if (!keyFile) throw new Error('indexnow: no <32-hex>.txt key file in site/public');
const key = readFileSync(new URL(keyFile, publicDir), 'utf8').trim();

const sitemap = readFileSync(new URL('../dist/windows/sitemap.xml', import.meta.url), 'utf8');
const urlList = [...sitemap.matchAll(/<loc>([^<]+)<\/loc>/g)].map((m) => m[1]);
if (urlList.length === 0) throw new Error('indexnow: sitemap has no URLs');

const res = await fetch('https://api.indexnow.org/indexnow', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json; charset=utf-8' },
  body: JSON.stringify({ host: 'runlumi.app', key, keyLocation: `https://runlumi.app/windows/${keyFile}`, urlList }),
});
// 200 and 202 mean accepted; anything else is reported but must not fail a deploy that already succeeded.
console.log(`indexnow: ${res.status} for ${urlList.length} URLs`);
if (![200, 202].includes(res.status)) console.log(`::warning::IndexNow returned ${res.status}: ${(await res.text()).slice(0, 300)}`);
