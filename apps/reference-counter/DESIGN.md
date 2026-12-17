# Reference Counter design system

> **The tally.** Signature: tally count. Hue: graphite.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
This is the factory's reference part: the plain, correct piece that others are measured against. Its idea is the oldest counter there is, the tally. It should feel exact and almost invisible, and show new authors how little a good app needs.

## Signature element
The **tally count** is the result itself: one large number that changes as you type, with the unit in words beside it. Under it, a short line explains how the count works when it might surprise (`1 emoji counts as 1 character`). There is nothing else to learn.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#4B4F54` | `#CDD2D8` | 7.1:1 light, 8.7:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 8.2:1 light, 11.3:1 dark |
| Tint: selected or signature background | `#EEEFF1` | `#2E3033` | Included in the accent row |

Graphite only. This app shows that a system can have character without a bright hue.

## Layout and type
- The text field fills the window; the count sits below it in a fixed-height bar.
- The count uses Segoe UI Variable Display at 28 px with tabular figures.
- 24 px window margin, 12 px between elements, the same as the template.
- Resizing only grows the text field.

## States and motion
- Empty: `0 characters` and an empty field with the cursor in it.
- Long text: the count stays responsive. If it lags, show the last exact value as `Counting…`.
- Motion: none. Digits change instantly.
- Live region: announce the count after typing pauses, not on each key.

## Voice
- Complete units and correct plurals in every locale.
- Say `characters` and explain them once as what people see as one character.
- No tips, promotion or extra statistics.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Graphite tile; four thick pale vertical strokes crossed by one thick diagonal stroke, a classic tally mark filling the tile. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#4B4F54`, `#CDD2D8` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Five clean grooves cut in pale stone, four upright and one diagonal, hard side light, monochrome. Accent color close to `#4B4F54`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: four upright strokes crossed by one.

## Avoid
- Abacus, calculator or `123` images
- Added features that make it a worse reference
- Color to look more important

## Design acceptance
- The count for emoji, combining marks and Vietnamese text matches the core tests.
- It is used as the first check for DPI, high contrast and text scaling in the shared template.
- Every value here can be traced to docs/DESIGN_SYSTEM.md.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
