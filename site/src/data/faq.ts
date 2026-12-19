// en-US source for the FAQ. Translations are keyed `faq.<id>.q` and `faq.<id>.a`;
// {count} is filled with the number of listed apps. Keep ids stable.
// Imported by Node scripts with type stripping: keep this file free of imports.

export interface Faq {
  readonly id: string;
  readonly q: string;
  readonly a: string;
}

export const faq: readonly Faq[] = [
  {
    id: 'download',
    q: 'Can I download these Windows apps today?',
    a: `Not yet. All {count} apps are prototypes and none has a public release, signed installer or Microsoft Store listing. Each app page will link to a download only once a signed build has passed its install, update and rollback tests.`,
  },
  {
    id: 'offline',
    q: 'Do the apps work offline?',
    a: 'They are designed to. Every app listed here does its core job on your PC with no account and needs no cloud service to do it; the only thing sent is anonymous usage statistics, which wait on your PC until there is a connection. The formal disconnected test (fresh install with radios off, restart and recovery) is part of each release check and has not been run on a release build yet. Bilingual Dictation needs a speech engine and model that you install yourself; it never downloads one on its own.',
  },
  {
    id: 'data',
    q: 'Do the apps collect data or show ads?',
    a: 'They show no ads and need no account, and what you open is meant to stay on your PC unless you copy or export it yourself. They do send anonymous usage statistics (app opens, session length) to our own server: not linked to you, not used for tracking, never including your files or text, and turned off with one switch in Settings. The privacy policy lists exactly what is sent. An outbound-traffic audit of each build is a release requirement and has not been done yet, so treat this as the design, not a verified result.',
  },
  {
    id: 'windows',
    q: 'Which versions of Windows are supported?',
    a: 'The apps target Windows 11 on x64 and ARM64. Development checks recorded so far ran on Windows 11 x64 PCs, and not every app has a recorded run yet. No ARM64 build has been installed and tested.',
  },
  {
    id: 'release',
    q: 'How is an app judged good enough to release?',
    a: 'An app must beat the best free and paid alternatives at its core job on the same task and machine: at least 30% less median task time, or an important result the alternatives cannot reach with reasonable effort. Until that is measured, any advantage is called a hypothesis. Safety, recovery, accessibility and export are never behind a paywall.',
  },
  {
    id: 'source',
    q: 'Are the apps open source?',
    a: 'The source is developed in a public GitHub repository, github.com/streamentry/windows-foundry, including each app’s product notes, test fixtures and failed checks.',
  },
];
