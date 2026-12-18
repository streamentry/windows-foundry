# Project Recovery design system

> **The cairn.** Signature: cairn. Hue: moss.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Hikers stack stones so the next person, or they themselves, can find the way again in fog. A checkpoint is a cairn: built on purpose, small, and placed where you will need it. Opening this app after a reboot should feel like seeing one through the mist: you know where you are and which way to go.

## Signature element
Each checkpoint is a **cairn**: the next action is the top stone, large and first. The resources are the stones beneath it. Each is checked when opened: solid when found, outlined when missing, dotted when not checked (links are never probed). The user reads from the top: what was I doing, and is everything still there? Each stone has its own `Open`.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#48652F` | `#B7D69A` | 5.9:1 light, 8.3:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.6:1 light, 10.7:1 dark |
| Tint: selected or signature background | `#EDF5E4` | `#263220` | Included in the accent row |

Moss is for the top stone and the main action. Missing resources use an outline and the word `Missing`, with the path shown.

## Layout and type
- Resume view first: next action at 24 px, then resources in one column. Creating a checkpoint is the second view.
- Resource rows: kind icon, short name, dimmed full path, state and `Open`.
- Paths truncate in the middle; the file name is always visible.
- The plaintext notice sits beside the save location, where it matters.

## States and motion
- Empty: `Leave yourself a marker before you stop.` with the next-action field focused.
- Missing item: that row explains and the others still work. Never block the whole project.
- Saved: show the file's location with `Show in folder`.
- Motion: stones appear top first in 150 ms total; no bounce or stacking play.

## Voice
- Talk to the user's future self: `Next: finish the parser test.`
- Links: `Not checked. Opens in your browser.`
- Never claim to restore windows, sessions or unsaved work.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Three smooth stacked stones, wide at the base, the top one slightly offset and brighter. Flat shapes with clear gaps that survive at 16 px. Moss top stone. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#48652F`, `#B7D69A` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Low stone cairn on a ridge in thick fog, faint path beyond it, moss green and gray, large calm sky for a headline. Accent color close to `#48652F`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: three stacked stones with an offset top stone.

## Avoid
- Lifebuoys, clocks with back arrows and cloud backup icons
- Window-layout thumbnails that imply layout restore
- An `Open everything` button as the main action

## Design acceptance
- After a simulated reboot, users state their next action within 5 seconds of opening a checkpoint.
- Found, missing and unchecked differ by shape and word.
- Every resource can be opened with the keyboard alone, one at a time.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
