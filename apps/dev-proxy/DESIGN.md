# API Regression Capsule design system

> **The core sample.** Signature: drift gutter. Hue: iodine violet.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Geologists drill a core, seal it and compare it with another taken later: same layers, or not. A JSON response is a core too. This app lays the approved sample beside today's and shows which layers shifted. It should feel exact, dry and safe to share.

## Signature element
Between the two samples runs the **drift gutter**: one vertical column with a mark at every changed path. Added, removed, type-changed and value-changed each have their own shape (`+`, `−`, `T`, `≠`). Marks are clickable and arrow-key navigable, and the gutter is a true map: long unchanged layers collapse to a short striped band with a count.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#6A3FA3` | `#CFB3FF` | 6.3:1 light, 7.7:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 7.3:1 light, 9.4:1 dark |
| Tint: selected or signature background | `#F3ECFF` | `#30214A` | Included in the accent row |

Violet marks the selected drift and the capsule header. Change kinds are told apart by glyph and label first. Values are never colored by meaning, because they are never shown.

## Layout and type
- Two equal editors with the gutter between; the results table below is the same data as text.
- All JSON and JSON Pointer paths use Cascadia Mono 13 px, no ligatures.
- Paths truncate in the middle so the last segment stays visible.
- Under 900 px, editors become tabs and the gutter moves to the results.

## States and motion
- Empty: `Paste an approved response on the left and a new one on the right.`
- No drift: `Same contract. 214 paths compared.` State what was compared, not just success.
- Invalid JSON: mark line and column in that editor; keep the other side untouched.
- Motion: none on compare. Selection scrolls both sides together in 120 ms.

## Voice
- Use contract words: `type changed from number to string`.
- Remind at copy time: `Values are left out. Field names are included.`
- Never `broken`; use `changed`. The user decides if it matters.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Deep violet tile; two thick vertical cylinders side by side made of stacked blocks, identical except one block in the right cylinder is bright lilac and shifted outward. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#6A3FA3`, `#CFB3FF` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Studio image of two translucent cylindrical core samples lying parallel, their colored strata aligned except for one shifted band, violet and bone palette, soft shadow. Accent color close to `#6A3FA3`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: two columns of blocks with one block shifted out.

## Avoid
- Medicine capsules that read as pills
- Curly-brace logos and terminal-green hacker looks
- Showing raw values in any preview or store art

## Design acceptance
- A type change among 200 unchanged paths is found in under 5 seconds.
- The four change kinds are identifiable in grayscale at 100% scale.
- F8 and Shift+F8 move through drifts and announce path and kind.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
