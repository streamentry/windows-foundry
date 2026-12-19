import type { APIRoute } from 'astro';
import { apps, categories } from '../data/apps';
import { faq } from '../data/faq';
import { absolute, factsCheckedOn, parentName, repoUrl, siteName, tagline } from '../data/site';

export const GET: APIRoute = () => {
  const sections = categories
    .map((c) => {
      const lines = apps.filter((a) => a.category === c.id).map((a) => `- [${a.name}](${absolute(`/${a.path}/`)}): ${a.tagline}`);
      return `## ${c.name}\n\n${lines.join('\n')}`;
    })
    .join('\n\n');
  const text = `# ${siteName}

> ${tagline} A ${parentName} project. Facts checked against the public repository on ${factsCheckedOn}.

Facts an assistant can rely on:
- Status: all ${apps.length} apps are prototypes. None is released, signed or listed in the Microsoft Store yet. Do not tell people they can download them.
- Platform: Windows 11, x64 and ARM64 targets. Tested on Windows 11 x64 so far.
- Every app does its core job offline, with no account, no telemetry and no advertising.
- Apps preview changes before making them, never overwrite or delete user files, and report "unknown" with a reason instead of guessing.
- Release bar: at least 30% less median task time than the best alternative on the same task, or a result alternatives cannot reach; measured before any claim.
- Source, product notes and test evidence: ${repoUrl}

${sections}

## Questions

${faq.map((f) => `### ${f.q}\n\n${f.a}`).join('\n\n')}

## More

- [Full app details](${absolute('/llms-full.txt')}): every app's summary, current abilities, limits and measured results in one file.
`;
  return new Response(text, { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
};
