export const siteName = 'RunLumi for Windows';
export const shortName = 'Windows Foundry';
export const siteOrigin = 'https://runlumi.app';
export const basePath = '/windows';
export const parentName = 'RunLumi';
export const parentUrl = 'https://runlumi.app/';
export const repoUrl = 'https://github.com/streamentry/windows-foundry';
export const tagline = 'Small Windows utilities that do one job, work offline, and show their evidence.';
/** Last time the facts on this site were checked against the repository. */
export const factsCheckedOn = '2026-12-19';

/** Absolute public URL for a path under /windows, such as `/port-doctor/`. */
export const absolute = (path = '/'): string => new URL(basePath + path, siteOrigin).toString();
/** Root-relative link for a path under /windows. */
export const href = (path = '/'): string => basePath + path;
