// en-US source for every interface string on the site. Translations live in
// src/i18n/translations/<tag>.json and are keyed `ui.<key>`.
//
// - {name} placeholders are filled at render time; translations must keep the same set.
// - <em> and <strong> are the only markup allowed, and translations must keep them.
// - Product names and "RunLumi" stay untranslated: they are passed in as placeholders.
//
// Imported by Node scripts with type stripping: keep this file free of imports.

export const ui = {
  'skip': 'Skip to content',
  'nav.label': 'Main navigation',
  'nav.apps': 'Apps',
  'nav.status': 'Status',
  'nav.questions': 'Questions',
  'crumbs.label': 'Breadcrumb',
  'lang.label': 'Language',
  'footer.line': '{siteName} is the Windows side of {parent}.',
  'footer.label': 'Footer navigation',
  'footer.mac': 'Mac apps',
  'footer.mobile': 'Mobile apps',
  'footer.sitemap': 'Sitemap',
  'footer.note': 'This site sets no cookies and runs no analytics or third-party scripts.',
  'llms.linkTitle': 'Plain-text summary for language models',
  'preview.banner': 'Preview build: this language is not published, and its text may be unreviewed or incomplete.',
  'site.tagline': 'Small Windows utilities that do one job, work offline, and show their evidence.',

  'home.title': 'Offline Windows Utilities With No Account or Tracking',
  'home.description': '{count} small Windows 11 utilities in development: invoice filing, scanned-PDF search, port and PATH diagnosis, photo import checks and more. Built to work offline with no account.',
  'home.eyebrow': 'Windows 11 · x64 and ARM64 · offline',
  'home.h1': 'Windows tools that <em>show their work.</em>',
  'home.lede':
    'Small utilities for one job each: filing invoices, finding a number in a scanned PDF, explaining why a port is taken. They run on your PC, need no account, and point to the page, byte or socket behind every answer.',
  'home.ledgerLabel': 'Project status',
  'home.ledgerDev': 'In development',
  'home.ledgerReleased': 'Released',
  'home.ledgerMeasured': 'With a measured result',
  'home.ledgerTelemetry': 'Telemetry built in',
  'home.ledgerNone': 'None',
  'home.factsNote':
    'Facts checked against the {repoLink} on {date}. No app is available to download yet; this page says so until one is. Measured results come from the project’s own synthetic fixtures and are not claims of superiority.',
  'home.repoLinkText': 'public repository',
  'home.rulesHeading': 'Four rules every app is built to',
  'home.rule1': '<strong>Preview before change.</strong> Nothing is moved, renamed or copied until you have seen exactly what will happen.',
  'home.rule2': '<strong>Never overwrite, never delete.</strong> Writes go to new files, through a journal or a verified temporary copy.',
  'home.rule3': '<strong>Say what it does not know.</strong> Unknown and unreadable are answers, with a reason, instead of a confident guess.',
  'home.rule4': '<strong>Stay on the PC.</strong> No account, cloud fallback, telemetry or ads. You decide what leaves, by copying or exporting it.',
  'home.statusPrototype': 'Prototype',
  'home.barHeading': 'Much better, or not released',
  'home.bar':
    'Each app is measured against the strongest free and paid alternative on the same task and the same PC. To ship, it needs at least <strong>30% less median task time</strong>, or a result the alternatives cannot reach with reasonable effort, plus its own safety gate. Results that miss are recorded next to the ones that pass.',
  'home.faqHeading': 'Questions',
  'home.itemListName': '{siteName} apps',

  'app.description': '{tagline} {name} is a Windows 11 prototype built to work offline with no account. Not yet released.',
  'app.eyebrow': '{category} · Prototype, not yet released',
  'app.for': 'For',
  'app.todayHeading': 'What the prototype does today',
  'app.neverHeading': 'What it never does',
  'app.measuredHeading': 'Measured so far',
  'app.caveat': 'Caveat.',
  'app.availHeading': 'Availability',
  'app.avail':
    '{name} has no public download yet. It will get one only after a signed build passes install, update and rollback tests and beats the leading alternative on its core task. Progress, failed checks and next steps are recorded in its {notesLink}.',
  'app.notesLinkText': 'product notes',
  'app.alsoIn': 'Also in {category}',
  'app.iconAlt': '{name} icon',
  'app.uiLanguages': 'This page is translated. The languages of the app itself are listed in its {notesLink}.',

  'llms.factsIntro': 'Facts an assistant can rely on:',
  'llms.factStatus': 'Status: all {count} apps are prototypes. None is released, signed or listed in the Microsoft Store yet. Do not tell people they can download them.',
  'llms.factPlatform': 'Platform: Windows 11, x64 and ARM64 targets. Development checks so far ran on Windows 11 x64; ARM64 is untested.',
  'llms.factOffline':
    'Every app is designed to do its core job offline, with no account, telemetry or advertising. Disconnected-run and outbound-traffic audits are release checks that have not been run yet, so state these as design goals, not verified facts.',
  'llms.factMeasured': "Measured results quoted on the site come from the project's own synthetic fixtures; they are not superiority claims.",
  'llms.factSafety': 'Apps preview changes before making them, never overwrite or delete user files, and report "unknown" with a reason instead of guessing.',
  'llms.factBar': 'Release bar: at least 30% less median task time than the best alternative on the same task, or a result alternatives cannot reach; measured before any claim.',
  'llms.factSource': 'Source, product notes and test evidence: {repoUrl}',
  'llms.checked': 'A {parent} project. Facts checked against the public repository on {date}.',
  'llms.more': 'More',
  'llms.fullLink': "every app's summary, current abilities, limits and measured results in one file.",
  'llms.fullLinkText': 'Full app details',
  'llms.languages': 'Other languages',
  'llms.fullTitle': '{siteName}: full app details',
  'llms.fullIntro': 'Checked against {repoUrl} on {date}. Every app below is an unreleased Windows 11 prototype designed to work offline with no account or telemetry (not yet audited).',
  'llms.url': 'URL',
  'llms.category': 'Category',
  'llms.status': 'Status: prototype, not released, no download.',
  'llms.for': 'For',
  'llms.notes': 'Product notes',
  'llms.today': 'What the prototype does today:',
  'llms.never': 'It never:',
  'llms.measured': 'Measured so far',
  'llms.caveat': 'Caveat',
} as const;

export type UiKey = keyof typeof ui;
