import type { APIRoute } from 'astro';
import { sourceLocale } from '../i18n';
import { llmsTxt } from '../i18n/llms';

export const GET: APIRoute = () => new Response(llmsTxt(sourceLocale), { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
