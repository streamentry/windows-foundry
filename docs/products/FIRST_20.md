# First 20 product ideas

All 20 founder-submitted ideas are recorded. #9 is a feature direction of #1, and #13 is an advanced scope of #4. This is 18 distinct products, not 20 separate clones. Names are provisional and not trademark-cleared. No ranking or market validation is claimed.

| # | Product | Slug | Free wedge | Potential paid value | State |
| --- | --- | --- | --- | --- | --- |
| 1 | Context Manager | workspace-restore | Save and reopen apps and folders | Multiple named layouts, resilient restoration and browser adapters | planned |
| 2 | Customizable status bar | deskbar | CPU, RAM and clock bar | Custom widgets, layouts and monitors | planned |
| 3 | Desktop Organizer | desktop-organizer | Manual groups and layout save | Rules, profiles and multi-monitor layouts | planned |
| 4 | Context Menu Manager | context-menu-manager | Read-only inventory of supported entries | Supported reversible changes and backups | planned |
| 5 | Rules-based File Organizer | file-organizer | Manual extension rules and previewed moves | Custom rules, scheduled folders, history and undo | prototype |
| 6 | Smart Local Search | local-search | Filename and text index | Local OCR and tags | planned |
| 7 | Rich Clipboard Manager | clipbox | Explicitly enabled text history | Images, favorites and formatting | planned |
| 8 | AI Duplicate Finder | duplicate-finder | Exact hash duplicates and review | Local visual similarity and safe review | planned |
| 9 | Context Switcher | workspace-restore | Same base as #1 | Project notes and browser workspace restoration | merged-into-1 |
| 10 | System-wide Dictation | local-dictation | Push-to-talk offline transcription | Model switching, custom vocabulary and shortcuts | planned |
| 11 | Focus Blocker | focus-blocker | Voluntary focus timer and reminders | Schedules and explicit app restrictions with escape hatch | planned |
| 12 | Macro Recorder | macro-recorder | Local user-initiated macro recording and replay | Editing, schedules, reusable steps | planned |
| 13 | Advanced Context Menu Customizer | context-menu-manager | Same inventory as #4 | Advanced supported reversible operations | merged-into-4 |
| 14 | Local AI Prompt Wrapper | local-ai-workbench | Connect to local Ollama endpoint | Local document retrieval, citations and presets | planned |
| 15 | Environment Variable Manager | path-lens | Read-only user/system PATH, duplicate preview and copy | Backups, reversible user-scoped edit and profiles | prototype |
| 16 | Local Dev Proxy | dev-proxy | Explicit local HTTP mock endpoints | Rules and test fixtures; opt-in TLS only | planned |
| 17 | Lightweight Screen Recorder | screen-clip | Explicit region capture | GIF, presets, annotation and export profiles | planned |
| 18 | Batch Converter | batch-converter | Image resize and format conversion | Presets, batch queues and video adapters | planned |
| 19 | Auto Theme Switcher | theme-schedule | Local time schedule and manual override | Sunrise/sunset and profile rules | planned |
| 20 | Local Port Monitor | port-lens | TCP/UDP snapshot with PID and process filtering | History, changes and export | prototype |

## First wave

Start #5 File Organizer, #15 Path Lens, #20 Port Lens in parallel: deterministic logic, useful immediately, low infrastructure, no kernel driver, no external account, no payment integration. #5 is the commercial hypothesis; #15 and #20 are complementary power-user utilities and exercise the factory. Scope #15 deliberately excludes registry writes until backup/restore and broadcast behavior are tested. #20 deliberately excludes process termination and network interception. #5 never overwrites, never deletes, never scans recursively; explicitly confirm moves and report per-file outcome. Its initial rules are fixed, not a full Hazel equivalent.

The first wave is prototype source code, not shipping builds. Before expanding, get the reference foundation and each prototype green on Windows, run the full quality gates, then validate demand with real users. Next candidates #7 clipboard (privacy boundaries first), #18 image conversion, #8 duplicate finder (review, never automatic deletion).

## Freemium contract

Free must complete a real job, without a time bomb, intrusive ads, account, telemetry by default, or forced subscription. Pro may automate frequent tasks, unlock advanced workflows or saved profiles. No app makes core safety, export, undo or accessibility a paid-only feature. Prefer a one-time purchase for offline utilities unless ongoing value justifies recurring payments. Prices and entitlement design require actual customer evidence. No fake testimonials, cloned branding, or published placeholder apps.

## Validation

For each first-wave app: talk to at least 5 target users, observe 3 complete the job, compare against existing tools, obtain at least one credible payment signal before building expensive Pro scope. Record failures and actual evidence, not feature counts. Advance one app to golden release before multiplying production apps. Stop a duplicate/no-demand product unless a differentiated job is demonstrated.

Catalog source of truth: first-20.json. Lifecycle: planned -> prototype -> beta -> ready -> retired (merged ideas remain traceable).
