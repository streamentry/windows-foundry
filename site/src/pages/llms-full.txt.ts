import type { APIRoute } from 'astro';
import { apps, categories } from '../data/apps';
import { absolute, factsCheckedOn, repoUrl, siteName } from '../data/site';

export const GET: APIRoute = () => {
  const body = apps
    .map((a) => {
      const cat = categories.find((c) => c.id === a.category)?.name ?? '';
      const evidence = a.evidence ? `\nMeasured so far: ${a.evidence.result}\nCaveat: ${a.evidence.caveat}\n` : '';
      return `## ${a.name}

URL: ${absolute(`/${a.path}/`)}
Category: ${cat}
Status: prototype, not released, no download.
For: ${a.audience}
Product notes: ${repoUrl}/blob/main/apps/${a.id}/PRODUCT.md

${a.summary}

What the prototype does today:
${a.today.map((t) => `- ${t}`).join('\n')}

It never:
${a.never.map((t) => `- ${t}`).join('\n')}
${evidence}`;
    })
    .join('\n');
  const text = `# ${siteName}: full app details\n\nChecked against ${repoUrl} on ${factsCheckedOn}. Every app below is an unreleased Windows 11 prototype designed to work offline with no account or telemetry (not yet audited).\n\n${body}`;
  return new Response(text, { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
};
