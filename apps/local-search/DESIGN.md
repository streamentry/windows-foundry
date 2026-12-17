# Document Finder design system

> **The highlighter.** Signature: evidence strip. Hue: highlighter chartreuse.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Finding a clause is only half of it; you must show someone the page. This app works like a highlighter in a steady hand: it goes to the line, marks it and leaves the page otherwise alone. It should feel bright, direct and certain about what it has not read.

## Signature element
Every result is an **evidence strip**: the original line with the match struck in highlighter, one dimmed line of context on each side, then file name and line or page number. Strips stack like clippings. Above them a **coverage line** states what was searched and what was not (`312 read · 4 skipped`), and it can never be dismissed.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#4C6900` | `#BADB5E` | 5.6:1 light, 8.4:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.3:1 light, 10.9:1 dark |
| Tint: selected or signature background | `#F1F8D9` | `#2A3314` | Included in the accent row |
| Match highlight | `#DDF27A` | `#DDF27A` | 13.9:1 with `#1B1B1B` text |

Chartreuse is a background stroke behind matches: `#DDF27A` with `#1B1B1B` text in both themes (contrast measured below). The darker accent is for buttons and links.

## Layout and type
- Search field first, full width, focused at launch. The folder is a chip beside it.
- Results group by file, with the count in the header. One column: evidence needs width.
- Lines keep their original text and spacing in Cascadia Mono 13 px.
- Coverage opens into a list of skipped files with the reason for each.

## States and motion
- Empty: the field, the folder and one example, `Try an invoice number or a phrase`.
- No match: `Not found in 312 files. 4 could not be read.` The gap is always part of the answer.
- Capped: `Showing the first 500 matches`, with a way to narrow.
- Motion: results append in order and never reshuffle under the pointer.

## Voice
- Precise: `Line 42`, not `near the top`.
- Say `not found in what was read`, never `does not exist`.
- No relevance stars or smart-ranking claims.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Dark olive green tile; three thick near-white horizontal text bars, the middle one covered by a wide slanted chartreuse highlighter stroke running past both ends. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#4C6900`, `#BADB5E` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Abstract macro of one broad translucent chartreuse marker stroke across stacked white paper edges, hard light, graphic and bold. Accent color close to `#4C6900`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: highlighter stroke slanting between two text bars.

## Avoid
- Magnifying glasses
- Highlight color as text on white
- Hiding skipped files behind a tooltip

## Design acceptance
- The match is the first thing seen in each strip (checked with a 1-second exposure).
- Search starts from launch with typing and Enter only.
- Coverage is visible in every result state, including zero results.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
