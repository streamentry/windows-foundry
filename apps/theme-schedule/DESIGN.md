# Quiet Theme design system

> **The stage lamp.** Signature: baseline pair. Hue: warm taupe.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Before a show, the stage manager sets the lamps and marks their position. If one moves, they see it. This app marks how the PC looked when a presentation began and tells you if it changes. It should feel like backstage: dim, prepared and out of sight. Art production waits while the product is on commercial HOLD.

## Signature element
The **baseline pair** shows each setting as two lamps: `At start` and `Now`. When they match they join into one shape. When they differ they separate and the change is written between them with its time. An unreadable setting is an unlit outline, `Unknown`. The whole state of the session is whether the pairs are joined.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#6C5A48` | `#DFC9B2` | 5.7:1 light, 8.3:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.5:1 light, 10.7:1 dark |
| Tint: selected or signature background | `#F5EFE9` | `#352E27` | Included in the accent row |

Taupe is for the session marker and primary button. The lamps use real light and dark fills with a visible outline in both themes, because they represent light and dark.

## Layout and type
- One small window: session state, three pairs (apps, Windows, high contrast) and one action.
- Each pair is a row with a label, two lamps and a sentence.
- The change history is a plain list below, newest first, with times.
- `Open Windows personalization` is a link-style button, since the fix happens there.

## States and motion
- Before: `Start before you present. Nothing is changed.`
- Unchanged: `Same as when you started, 14:02.`
- Changed: the pair separates and the sentence says what changed. No sound and no toast during a presentation.
- Motion: a 150 ms separation, once; none with reduced motion.

## Voice
- Backstage voice: short, low, factual.
- Say `observes`, never `protects`, `locks` or `restores`.
- Keep `Experimental` visible in the title area.

## Logo and art
Commercial HOLD: do not generate final art yet. Generate with Codex image generation under the AGENTS.md rules. Status: not generated.

**Logo prompt:** A circle split vertically into a light and a dark half, held by one thick bracket below, like a lamp yoke. Taupe bracket. No sun and no moon. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#6C5A48`, `#DFC9B2` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Dark theatre wing with one unlit lamp on a stand and a taped floor mark, taupe and black, quiet. Generate only after the HOLD is lifted. Accent color close to `#6C5A48`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: circle split into light and dark halves held by a bracket.

## Avoid
- Sun and moon icons
- A toggle that looks as if it changes the theme
- Generating final art while on HOLD

## Design acceptance
- Users correctly say that the app does not change settings after one look.
- Joined, separated and unknown pairs differ by shape in high contrast.
- Nothing appears over a full-screen presentation.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
