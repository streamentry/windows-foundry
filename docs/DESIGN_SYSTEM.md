# Shared design foundation

Every app shares the same Windows foundation and has its own identity. This file defines the foundation and registers the identities. Each `apps/<slug>/DESIGN.md` defines what is unique. If they conflict, accessibility wins, then this file, then the app file.

These are design targets. Current prototypes mostly use default WinUI styling; nothing here is evidence that an app already meets them.

## Publisher brand: runlumi.app/windows
The public site is Lumi's own site, so its chrome follows the Lumi brand: [RunLumi/brand.runlumi DESIGN.md](https://github.com/RunLumi/brand.runlumi/blob/main/DESIGN.md) (Civic Editorial Intelligence). Apply it to `site/` only:
- **Colors:** the canonical Lumi values, unchanged (Paper White `#f4f0e8` canvas, white evidence sheets, Civic Navy `#102a43` headings, Ink `#172033` body, Soft Slate `#5e6677` metadata, Lumi Blue `#006093` for links, focus and small marks only). Light only; one Civic Navy inversion per page.
- **Type:** Geist and Geist Mono, self-hosted from `@fontsource-variable/*` (OFL, notice in `site/public/licenses/`); no font CDN.
- **Material:** 1px archival borders, 8 px cards and controls, 12 px sheets, navy-tinted shadows only. Glass only on the floating header, with an opaque fallback and a reduced-transparency/more-contrast treatment.
- **Mark:** the folded-L Lumi logo appears in the site header only. It is Cloudjet property (see `site/src/assets/brand/NOTICE.md`) and never goes into an app icon, Store art or package logo.
- **App identity stays:** each app keeps its registered hue and logo below. On the site an app's hue is a 3 px rail beside its own content, not page decoration.

The apps themselves keep the Windows foundation below (Segoe UI Variable, WinUI, light/dark/high contrast). The Lumi brand does not change app UI.

## Principles
1. **The job is the design.** One idea from the core job shapes the layout, logo and words.
2. **One signature, well made.** Spend the originality on one useful element. Keep everything around it native and quiet.
3. **Show the evidence.** Display what was read, what was skipped and what is unknown. An unknown never looks like a success.
4. **Calm by default.** No movement, sound or color without a reason the user would agree with.
5. **Faster than the alternative.** A signature element that does not help the measured task is decoration; remove it.

## Foundation
- **Controls:** WinUI 3 controls, focus visuals and Segoe Fluent Icons. Custom drawing only for the signature element, with a full UI Automation equivalent.
- **Surfaces:** Mica window background where available, otherwise the solid theme background. One card level at most; no nested cards.
- **Space:** 4 px grid. Use 4, 8, 12, 16, 24, 32 and 48. Window margin 24 px, or 16 px when narrower than 640 px.
- **Shape:** 4 px corners on controls, 8 px on cards and dialogs. Do not mix other radii.
- **Type:** Segoe UI Variable. Caption 12/16, body 14/20, body large 18/24, subtitle 20/28, title 28/36. Cascadia Mono only for code, paths and raw content. Use tabular figures for changing or compared numbers. Text scales with the Windows setting.
- **Color:** neutrals come from WinUI theme resources. The app accent covers about 10% of a screen or less. Success, caution and critical use system colors with an icon and words. In high contrast, use only system colors and drop all app colors.
- **Motion:** 120–200 ms, ease-out, for cause and effect only. Never loop. Respect the Windows animation setting; every state must be clear without motion.
- **Targets:** at least 32 × 32 px for pointer, 40 × 40 px when touch is likely.
- **Layout:** works from 400 px wide and at 200% scale, mirrors for right-to-left, and allows 40% text growth.

## Words
Sentence case. Verbs on buttons, with the number or object when known (`Copy 14 shortcuts`). Errors say what happened, what was left unchanged and what to do next. All strings, including examples in the app files, live in localization resources; translate for meaning.

## Logo and art
Follow the generation and provenance rules in [the design and art guide](agents/design-and-art.md). In addition:
- One idea, one silhouette, at most three colors. The silhouette must be recognizable in solid black at 16 px.
- Draw 16 and 24 px versions separately when detail is lost; do not only scale down.
- Icons have no text, gloss or long shadow, and no generic AI look such as purple gradients, glowing orbs or sparkles.
- Export ICO with 16, 20, 24, 32, 40, 48, 64 and 256 px, plus transparent PNG at 256 and 1024 px. Keep each committed PNG under 1 MB.
- The build picks up `assets/icon.ico` on its own: it is embedded in the exe and `shared/AppIcon.cs` applies it to the window. Add the package logos to `apps/<slug>/store/assets/`; the tool tests check them.
- Compare new icons side by side with this registry and the named incumbents before accepting them.

Provenance entry for `assets/README.md`:

| File | Purpose | Prompt | Tool and date | Edits | Checked by | Similarity check |
| --- | --- | --- | --- | --- | --- | --- |

## Identity registry
No two apps may share an idea, silhouette or signature. Related hues are allowed only when the silhouettes are clearly different.

| App | Idea | Hue, light / dark | Logo silhouette | Signature |
| --- | --- | --- | --- | --- |
| [Marketplace Delivery Converter](../apps/batch-converter/DESIGN.md) | The go/no-go gauge | Kraft ochre `#875600` / `#F2B84B` | Notched square gauge with a smaller square inside | Contract gauge |
| [Private ClipBox](../apps/clipbox/DESIGN.md) | The slip that shortens | Faded rose `#A92F50` / `#FF9DB2` | Paper slip with one steep diagonal cut, standing in a shallow tray | Expiry edge |
| [Explorer Doctor](../apps/context-menu-manager/DESIGN.md) | The exploded menu | Verdigris `#0A6666` / `#62D3CF` | Three floating slanted plates with the middle one slid out | Menu anatomy strip |
| [QuietBar Travel](../apps/deskbar/DESIGN.md) | The night horizon | Deep indigo `#3F4DA6` / `#B0BAFF` | A low horizon line with one disc resting on it | Horizon line |
| [Desktop Reset](../apps/desktop-organizer/DESIGN.md) | The shadow board | Signal orange `#AD430B` / `#FFB28A` | Two-by-two board with one outlined empty slot | Shadow slots |
| [API Regression Capsule](../apps/dev-proxy/DESIGN.md) | The core sample | Iodine violet `#6A3FA3` / `#CFB3FF` | Two columns of blocks with one block shifted out | Drift gutter |
| [Photo Rescue](../apps/duplicate-finder/DESIGN.md) | The contact sheet | Film-edge blue `#00628A` / `#7CCFFF` | Film strip with one highlighted frame | Match marks |
| [Invoice Inbox](../apps/file-organizer/DESIGN.md) | The ledger stub | Ledger green `#276747` / `#8FDBB0` | Sheet with a torn-off stub below it | Evidence stub |
| [Intentional Focus](../apps/focus-blocker/DESIGN.md) | The thread back | Dusk mauve `#6B5278` / `#D9BFE6` | Open ring with a dot returning through the gap | Next-action line |
| [Document Change Evidence](../apps/local-ai-workbench/DESIGN.md) | The proofreader's margin | Blue pencil `#1D5CB8` / `#9DC5FF` | Two pages joined by one stepped link | Twin margin |
| [Bilingual Dictation](../apps/local-dictation/DESIGN.md) | Two voices, one weave | Brass `#6A6000` / `#DDD04F` | Two ribbons crossing once, then running side by side | Language weave |
| [Scanned Document Finder](../apps/local-search/DESIGN.md) | The highlighter | Highlighter chartreuse `#4C6900` / `#BADB5E` | Highlighter stroke slanting between two text bars | Evidence strip |
| [Reliable Checklist Macro](../apps/macro-recorder/DESIGN.md) | The interlock key | Brick `#8A4733` / `#F0B49E` | Slanted key on a square plate with one notch | Interlock step |
| [Command Doctor](../apps/path-lens/DESIGN.md) | The signal box | Signal jade `#00694F` / `#63DBB8` | Branching track with one route thrown | Resolution route |
| [Port Doctor](../apps/port-lens/DESIGN.md) | The harbour board | Harbour slate `#43607A` / `#AFCBE6` | One pointed hull inside a square dock | Berth diagram |
| [Reference Counter](../apps/reference-counter/DESIGN.md) | The tally | Graphite `#4B4F54` / `#CDD2D8` | Four upright strokes crossed by one | Tally count |
| [Bug Report Capsule](../apps/screen-clip/DESIGN.md) | The specimen card | Specimen magenta `#96307F` / `#FFA6E6` | Tilted card with one pin and one bar | Completeness pins |
| [Quiet Theme](../apps/theme-schedule/DESIGN.md) | The stage lamp | Warm taupe `#6C5A48` / `#DFC9B2` | Circle split into light and dark halves held by a bracket | Baseline pair |
| [Project Recovery](../apps/workspace-restore/DESIGN.md) | The cairn | Moss `#48652F` / `#B7D69A` | Three stacked stones with an offset top stone | Cairn |

## Acceptance for every app
Record the build, device and date in PRODUCT.md.
- [ ] The core task works with the keyboard only, and focus is always visible.
- [ ] Narrator reads the signature element's full meaning in a sensible order.
- [ ] Light, dark and high contrast are each checked on the real UI at 100%, 150% and 200%.
- [ ] Text contrast is at least 4.5:1, and 3:1 for large text and meaningful graphics.
- [ ] Every state (empty, running, partial, failed, finished) is designed, reachable and captured.
- [ ] Meaning survives grayscale and reduced motion.
- [ ] One right-to-left, one CJK and one long-text locale show no clipping.
- [ ] With the name hidden, the app can be told apart from the other apps and its incumbents.
- [ ] Median time for the core task is no worse with the signature element than without it.
