// Product copy for runlumi.app/windows. Every statement here must be backed by the
// app's PRODUCT.md or docs/STORE_RELEASE_TRACKER.md. Status comes from
// apps/<id>/app.foundry.json; whether an app is listed, and its measured results,
// come from apps/<id>/evidence.json (see evidence.ts). Keep facts there, not here.
import { headlineResult } from './evidence.ts';

export type CategoryId = 'documents' | 'developer' | 'desktop' | 'writing';

export interface Category {
  readonly id: CategoryId;
  readonly name: string;
  readonly blurb: string;
}

export interface AppEntry {
  /** Stable app slug, the folder name under apps/. Never change it. */
  readonly id: string;
  /** Public URL segment under /windows/, from the product name. */
  readonly path: string;
  /** Product name from the identity registry in docs/DESIGN_SYSTEM.md. */
  readonly name: string;
  /** The one plain search phrase this page answers, used in the title. */
  readonly phrase: string;
  readonly category: CategoryId;
  /** Registered hue: light theme, dark theme. */
  readonly hue: readonly [string, string];
  /** One line: the job, in the user's words. */
  readonly tagline: string;
  readonly summary: string;
  readonly audience: string;
  /** What the current beta actually does. */
  readonly today: readonly string[];
  /** Things it never does. */
  readonly never: readonly string[];
  /** Filled from the newest public result in apps/<id>/evidence.json; never written here. */
  readonly evidence?: { readonly result: string; readonly caveat: string; readonly date: string };
  readonly schemaCategory: 'BusinessApplication' | 'DeveloperApplication' | 'UtilitiesApplication' | 'MultimediaApplication';
}

export const categories: readonly Category[] = [
  { id: 'documents', name: 'Files & documents', blurb: 'Read, check and file what is already on your PC, with the page or byte that proves each answer.' },
  { id: 'developer', name: 'Diagnose & report', blurb: 'Explain a concrete Windows failure with evidence, and hand it to someone else without leaking secrets.' },
  { id: 'desktop', name: 'Desktop & routine', blurb: 'Get back to work after an interruption, without automation that acts behind your back.' },
  { id: 'writing', name: 'Voice & clipboard', blurb: 'Words that stay on the PC: local dictation and a clipboard that forgets on schedule.' },
];

const catalog: readonly Omit<AppEntry, 'evidence'>[] = [
  {
    id: 'file-organizer',
    path: 'invoice-inbox',
    name: 'Invoice Inbox',
    phrase: 'Offline invoice organizer for Windows',
    category: 'documents',
    hue: ['#276747', '#8FDBB0'],
    tagline: 'Turn a folder of invoices into a confirmed, filed monthly handoff.',
    summary:
      'Invoice Inbox reads PDFs and scans on your PC with the OCR built into Windows, pre-fills supplier, date, invoice ID and total from evidence it can show you, and files each confirmed invoice by month. Anything ambiguous goes to you, not to a guess.',
    audience: 'Freelancers and small offices who hand a month of invoices to a bookkeeper.',
    today: [
      'Reads PDFs (up to 5 pages) and scanned images locally with Windows PDF rendering and Windows OCR.',
      'Pre-fills a value only when two OCR passes agree; ambiguous dates, currencies and totals are routed to review.',
      'Shows every rename before anything moves, then files confirmed invoices as Filed\\YYYY-MM\\date supplier ID through a write-ahead journal.',
      'Remembers suppliers by their email address or website, so letterhead-only names need typing once.',
    ],
    never: ['Uploads a document', 'Accepts an OCR value without your confirmation', 'Deletes or overwrites a file', 'Gives accounting advice'],
    schemaCategory: 'BusinessApplication',
  },
  {
    id: 'local-search',
    path: 'document-finder',
    name: 'Scanned Document Finder',
    phrase: 'Search scanned PDFs offline on Windows',
    category: 'documents',
    hue: ['#4C6900', '#BADB5E'],
    tagline: 'Find an invoice or order number inside scanned PDFs, and see the page it is on.',
    summary:
      'Scanned Document Finder reads scanned PDFs, TIFFs, PNGs and JPEGs with Windows OCR and finds identifiers regardless of spacing and punctuation. Each hit shows the page image with the match highlighted, and it says plainly which pages could not be searched.',
    audience: 'Anyone who has to prove a document exists: accounts, claims, audits.',
    today: [
      'Searches one folder you choose; no text layer is needed in the documents.',
      'Exact matches first, then clearly labelled OCR-tolerant matches for look-alike characters such as O/0 and I/1.',
      'Shows the highlighted page, the file’s SHA-256 prefix and exports a citations CSV.',
      'Reports every page as read, empty or failed, and only says “every page was searched” when that is true.',
    ],
    never: ['Opens or downloads cloud-only files', 'Searches network folders', 'Sends a page anywhere'],
    schemaCategory: 'UtilitiesApplication',
  },
  {
    id: 'local-ai-workbench',
    path: 'document-change-evidence',
    name: 'Document Change Evidence',
    phrase: 'Compare two contract versions offline',
    category: 'documents',
    hue: ['#1D5CB8', '#9DC5FF'],
    tagline: 'See what really changed between two versions of a contract, clause by clause.',
    summary:
      'Document Change Evidence pairs clauses by their wording, ignores renumbering, re-wrapping and quote styles, and reports every changed word, number, obligation and exception with the clause and line in both versions.',
    audience: 'People who review revised contracts, policies and terms without a legal team.',
    today: [
      'Splits each version at numbered headings (1., 2.3, Section 4, Clause 5, Article 6, §7) or blank lines.',
      'Pairs clauses by wording, not position, so moved and renumbered clauses are not reported as rewrites.',
      'Flags every changed obligation (shall, may, must) and negation or exception (not, except, unless).',
      'Deterministic: no model, and the comparison makes no network request. Instructions inside a document are reported as text, never followed.',
    ],
    never: ['Sends a document to a cloud model', 'Gives legal advice', 'Hides a material change as formatting'],
    schemaCategory: 'BusinessApplication',
  },
  {
    id: 'duplicate-finder',
    path: 'photo-rescue',
    name: 'Photo Rescue',
    phrase: 'Find photos not yet in your archive',
    category: 'documents',
    hue: ['#00628A', '#7CCFFF'],
    tagline: 'Copy only the photos from an import that are not already in your archive.',
    summary:
      'Generic duplicate finders ask what you can delete. Photo Rescue asks what in this import is missing from your archive, labels every file with a reason, and copies exactly those files with a verified checksum. It never deletes, moves or overwrites.',
    audience: 'Families copying phones and cameras onto a PC with an archive sorted by year.',
    today: [
      'Labels each import file: identical, edited copy, probably archived, separate shot, RAW/JPEG partner, not in archive, or unreadable.',
      'Compares bytes for identical files and a visual signature plus capture time for edited copies.',
      'Copies through a temporary file, checks SHA-256 against the source, never over an existing file, and writes a manifest CSV.',
    ],
    never: ['Deletes, moves or overwrites a photo', 'Changes the import folder', 'Downloads OneDrive files-on-demand'],
    schemaCategory: 'MultimediaApplication',
  },
  {
    id: 'batch-converter',
    path: 'delivery-converter',
    name: 'Marketplace Delivery Converter',
    phrase: 'Resize images to marketplace limits offline',
    category: 'documents',
    hue: ['#875600', '#F2B84B'],
    tagline: 'Convert a batch of product photos to a marketplace’s size and file limits, and prove each one passes.',
    summary:
      'Save the marketplace’s rules once as a delivery contract: maximum size, fit or pad, minimum content size, maximum KB and background. Each output is resized, compressed to the highest quality that fits, and then re-checked by an independent JPEG parser.',
    audience: 'Small sellers who upload product photos to marketplaces with strict image rules.',
    today: [
      'Reads JPEG, PNG, BMP, TIFF and GIF, plus WebP and HEIC when the Windows codec is installed; up to 250 files per batch.',
      'Applies EXIF orientation and converts to sRGB; never upscales, and reports an image that cannot meet the minimum as infeasible.',
      'Searches JPEG quality from 0.98 down and keeps the best quality under the byte limit.',
      'Verifies every output with its own JPEG parser, not the Windows codec that wrote it.',
    ],
    never: ['Upscales an image to pass', 'Delivers a damaged source as a pass', 'Uploads your images'],
    schemaCategory: 'MultimediaApplication',
  },
  {
    id: 'port-lens',
    path: 'port-doctor',
    name: 'Port Doctor',
    phrase: 'Why is this port in use on Windows',
    category: 'developer',
    hue: ['#43607A', '#AFCBE6'],
    tagline: 'Explain why a local port bind or connection failed, with evidence and stated uncertainty.',
    summary:
      'Port Doctor answers “why can’t I bind or reach this port?” rather than listing sockets. It checks listeners, wildcard bindings and the excluded port ranges Windows reserves, and gives a typed verdict that says when it does not know.',
    audience: 'Developers running local servers, containers and WSL on Windows.',
    today: [
      'Verdicts: in use, reserved, address mismatch, listener present, no listener, no conflict observed, or unknown with a reason.',
      'Reads excluded port ranges, which netstat does not show, and explains error 10013 when a port falls inside one.',
      'Spots the localhost/IPv6 trap, such as a server on [::1] reached through 127.0.0.1.',
      'Copies a plain-text case report only when you choose to.',
    ],
    never: ['Kills a process', 'Changes firewall rules or port reservations', 'Probes a remote host'],
    schemaCategory: 'DeveloperApplication',
  },
  {
    id: 'path-lens',
    path: 'command-doctor',
    name: 'Command Doctor',
    phrase: 'Which program runs this command on Windows',
    category: 'developer',
    hue: ['#00694F', '#63DBB8'],
    tagline: 'Predict which file a command actually runs in Command Prompt or PowerShell, and why.',
    summary:
      'Command Doctor follows the real resolution rules of Command Prompt and Windows PowerShell 5.1 across PATH, PATHEXT, the working folder and built-in names, and shows where the prediction and what your shell reported disagree.',
    audience: 'Developers and IT staff fixing “the wrong version runs” problems.',
    today: [
      'Predicts the file a new cmd or PowerShell 5.1 session runs for a bare command name.',
      'Covers rules people trip over: PowerShell ignores quoted PATH entries and prefers .ps1 within a folder; cmd searches the current folder first.',
      'Compares against a pasted where.exe or Get-Command report to separate prediction from observation.',
    ],
    never: ['Runs a candidate program', 'Writes to the registry or your PATH', 'Executes text you paste'],
    schemaCategory: 'DeveloperApplication',
  },
  {
    id: 'dev-proxy',
    path: 'api-regression-capsule',
    name: 'API Regression Capsule',
    phrase: 'Check an API response contract offline',
    category: 'developer',
    hue: ['#6A3FA3', '#CFB3FF'],
    tagline: 'Turn one approved API response into a secret-free regression check.',
    summary:
      'API Regression Capsule compares the shape of a new JSON response with an approved one, so removed fields and type changes stand out and changed values do not. It imports from a HAR file and strips tokens, cookies and credentials before anything is saved.',
    audience: 'Developers who need to share an API regression without sharing secrets.',
    today: [
      'Reports removed required fields, type changes and new nulls as breaking; ignores values, page length and key order.',
      'Imports the first JSON response from a local HAR file, dropping headers and cookies.',
      'Replaces sensitive values and credential-shaped strings, and refuses to save if any removed value is still present after writing.',
    ],
    never: ['Acts as a proxy or intercepts TLS', 'Sends your HAR files or responses anywhere', 'Stores credentials'],
    schemaCategory: 'DeveloperApplication',
  },
  {
    id: 'screen-clip',
    path: 'bug-report-capsule',
    name: 'Bug Report Capsule',
    phrase: 'Step-by-step bug report with redaction',
    category: 'developer',
    hue: ['#96307F', '#FFA6E6'],
    tagline: 'Build a step-by-step bug report from one window, with masks that cannot leak.',
    summary:
      'Bug Report Capsule captures one window you pick, asks for a caption per step, burns masks into the pixels and writes a ZIP that is read back and verified before it is kept.',
    audience: 'Testers and support staff who send screenshots outside their team.',
    today: [
      'Captures only the chosen window’s own surface, so windows covering it are not included.',
      'Masks by drag or by typed coordinates; masks round outward and are burnt in before encoding.',
      'Strips PNG metadata, fixes ZIP timestamps and verifies the bundle before moving it into place.',
    ],
    never: ['Captures the whole screen or keystrokes', 'Writes an unmasked copy', 'Overwrites an existing file'],
    schemaCategory: 'DeveloperApplication',
  },
  {
    id: 'context-menu-manager',
    path: 'explorer-doctor',
    name: 'Explorer Doctor',
    phrase: 'Find what slows the right-click menu on Windows',
    category: 'developer',
    hue: ['#0A6666', '#62D3CF'],
    tagline: 'Time the add-ons in your classic right-click menu, and turn off the slowest one.',
    summary:
      'Explorer Doctor times the classic right-click menu for a file you choose, with each add-on and without it, and lists what each one adds with its file and publisher. You can turn off the slowest add-on for your account and turn it back on later.',
    audience: 'Power users and IT staff tracing a cluttered or slow Explorer menu.',
    today: [
      'Times the menu with repeated measurements, loading add-ons in a separate process, and reports each add-on that adds at least 100 ms.',
      'While timing, briefly turns add-ons off one at a time in your user registry settings, then restores them.',
      'Turns off the slowest add-on for your account when you ask, with Turn back on to undo it; no administrator rights needed. Turn it back on before you uninstall the app: Windows keeps the setting.',
      'Lists registered menu entries with search. Folders, drives and new-style Windows 11 menu items are not measured.',
    ],
    never: ['Runs a menu command', 'Changes add-on settings made by someone else', 'Claims an entry caused a problem from its presence alone'],
    schemaCategory: 'UtilitiesApplication',
  },
  {
    id: 'workspace-restore',
    path: 'project-recovery',
    name: 'Project Recovery',
    phrase: 'Reopen project files after a restart',
    category: 'desktop',
    hue: ['#48652F', '#B7D69A'],
    tagline: 'Save a project checkpoint and reopen only what is missing after a restart.',
    summary:
      'Project Recovery saves a portable checkpoint of a project: its next action, local files and folders, and links. Resume checks what is already open and opens only what is missing, then confirms each one actually appeared.',
    audience: 'People juggling several projects across restarts and interruptions.',
    today: [
      'Saves and loads a JSON checkpoint you can keep with the project; never overwrites one.',
      'Reads open File Explorer and Notepad windows and tabs (read-only) before opening anything.',
      'Lists each resource as opened and confirmed, already open, missing or not confirmed, and retries only failures.',
    ],
    never: ['Closes or moves a window', 'Captures your screen', 'Opens links during Resume'],
    schemaCategory: 'UtilitiesApplication',
  },
  {
    id: 'desktop-organizer',
    path: 'desktop-reset',
    name: 'Desktop Reset',
    phrase: 'Back up and restore desktop shortcuts',
    category: 'desktop',
    hue: ['#AD430B', '#FFB28A'],
    tagline: 'Back up desktop shortcuts and restore the ones that went missing.',
    summary:
      'Desktop Reset previews and copies .lnk and .url shortcuts between two folders you choose, checking each file’s hash at preview and at copy time and verifying the bytes written.',
    audience: 'Anyone rebuilding a desktop after a reset, a new PC or an over-eager cleanup.',
    today: [
      'Previews every shortcut copy and reports conflicts before anything is written.',
      'Verifies source hashes and written bytes, and reports each failure.',
    ],
    never: ['Overwrites a shortcut', 'Runs a shortcut', 'Moves files off your desktop'],
    schemaCategory: 'UtilitiesApplication',
  },
  {
    id: 'focus-blocker',
    path: 'intentional-focus',
    name: 'Intentional Focus',
    phrase: 'Gentle focus timer without app blocking',
    category: 'desktop',
    hue: ['#6B5278', '#D9BFE6'],
    tagline: 'A focus session that reminds you of your next step instead of locking you out.',
    summary:
      'Write your next action and start a session. If you switch to an app you listed, Intentional Focus shows your own words and offers Back to it or Stay 5 minutes. There is no lockout and no countdown to wait out.',
    audience: 'People who find hard blockers punishing and end up uninstalling them.',
    today: [
      'Voluntary session with a next action, pause, resume and end.',
      'Optional check-in list of apps; switching to one shows “You planned to” with your next action.',
    ],
    never: ['Blocks or kills an app', 'Monitors your activity', 'Claims a productivity or health benefit'],
    schemaCategory: 'UtilitiesApplication',
  },
  {
    id: 'macro-recorder',
    path: 'reliable-checklist-macro',
    name: 'Reliable Checklist Macro',
    phrase: 'Checklist that checks the right window',
    category: 'desktop',
    hue: ['#8A4733', '#F0B49E'],
    tagline: 'Check you are in the right window before you mark a step done.',
    summary:
      'Reliable Checklist Macro links each step you write to a real window and will not complete the step if that window does not match. It can also record one button in another app and press it later, only while the window and button still match.',
    audience: 'People doing routine work where one wrong window causes a mistake.',
    today: [
      'Links each checklist step to a window you pick, and checks that window before the step can be completed.',
      'Records one button press at a time; it does not replay a series of clicks or typing.',
      'Checks the window title, button name and type again just before pressing, and stops with a reason if anything has changed.',
      'Keeps steps only while the app is open.',
    ],
    never: ['Records your keystrokes', 'Presses by screen position or nearest match', 'Watches your windows in the background'],
    schemaCategory: 'UtilitiesApplication',
  },
  {
    id: 'deskbar',
    path: 'quietbar',
    name: 'QuietBar Travel',
    phrase: 'Lightweight battery and status bar for Windows',
    category: 'desktop',
    hue: ['#3F4DA6', '#B0BAFF'],
    tagline: 'Time, battery, connection, memory and CPU in one quiet native window.',
    summary:
      'QuietBar Travel shows the local clock, battery and power state, connection state, memory load and CPU use in a small native window that updates on events and can be paused.',
    audience: 'Laptop users who want status at a glance without a heavy widget suite.',
    today: ['Native window with clock, battery, connection, memory and CPU readings.', 'Pause updates at any time.'],
    never: ['Sends your status readings anywhere', 'Injects into the taskbar', 'Changes system settings'],
    schemaCategory: 'UtilitiesApplication',
  },
  {
    id: 'local-dictation',
    path: 'bilingual-dictation',
    name: 'Bilingual Dictation',
    phrase: 'Offline dictation for English and Vietnamese',
    category: 'writing',
    hue: ['#6A6000', '#DDD04F'],
    tagline: 'Transcribe recordings on your PC, with a glossary that fixes your names and terms.',
    summary:
      'Bilingual Dictation runs a whisper.cpp engine and model you install yourself to transcribe WAV files in English, Vietnamese or automatic language. A session glossary fixes multi-word terms and suggests, never silently applies, single-word ones.',
    audience: 'Bilingual professionals whose names and technical terms general dictation gets wrong.',
    today: [
      'Transcribes local WAV files with your own whisper.cpp executable and GGML model.',
      'Glossary fixes like “cube control” → kubectl, with one-click undo back to the engine’s text.',
      'Learns a correction only after you confirm it twice, and saves the glossary as plain text.',
    ],
    never: ['Downloads a model automatically', 'Falls back to a cloud service', 'Applies a single-word guess silently'],
    schemaCategory: 'MultimediaApplication',
  },
  {
    id: 'clipbox',
    path: 'private-clipbox',
    name: 'Private ClipBox',
    phrase: 'Private clipboard that expires',
    category: 'writing',
    hue: ['#A92F50', '#FF9DB2'],
    tagline: 'Keep snippets for minutes, not forever, and out of clipboard history.',
    summary:
      'Private ClipBox keeps named snippets for 5, 30 or 60 minutes in this session only. Capture from other apps is off by default and limited to apps you name, and copies opt out of Windows clipboard history and roaming.',
    audience: 'People who paste addresses, codes and account numbers and want them gone afterwards.',
    today: [
      'Add snippets by typing or pasting; opt in to capture only from apps you name.',
      'Search, expire after 5, 30 or 60 minutes, or clear all at once.',
      'Copies request exclusion from Windows clipboard history and cloud roaming.',
    ],
    never: ['Monitors the clipboard by default', 'Saves snippets to disk', 'Syncs anything'],
    schemaCategory: 'UtilitiesApplication',
  },
];

export const apps: readonly AppEntry[] = catalog.map((a) => {
  const r = headlineResult(a.id);
  return r ? { ...a, evidence: { result: r.result, caveat: r.caveat, date: r.date } } : a;
});

export const appByPath = (path: string): AppEntry | undefined => apps.find((a) => a.path === path);
export const appsIn = (category: CategoryId): readonly AppEntry[] => apps.filter((a) => a.category === category);
