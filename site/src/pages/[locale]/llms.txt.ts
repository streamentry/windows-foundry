import type { APIRoute, GetStaticPaths } from 'astro';
import { otherLocales, type Locale } from '../../i18n';
import { llmsTxt } from '../../i18n/llms';

export const getStaticPaths = (() => otherLocales.map((locale) => ({ params: { locale: locale.path }, props: { locale } }))) satisfies GetStaticPaths;

export const GET: APIRoute = ({ props }) => new Response(llmsTxt((props as { locale: Locale }).locale), { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
