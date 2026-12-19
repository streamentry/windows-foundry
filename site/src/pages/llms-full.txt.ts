import type { APIRoute } from 'astro';
import { sourceLocale } from '../i18n';
import { llmsFullTxt } from '../i18n/llms';

export const GET: APIRoute = () => new Response(llmsFullTxt(sourceLocale), { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
