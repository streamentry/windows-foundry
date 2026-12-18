# Desktop Reset design system

> **The shadow board.** Signature: shadow slots. Hue: signal orange.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Workshops paint the outline of each tool on the wall so anyone can see what is missing and where it goes back. This app makes that board for desktop shortcuts. Setting up a new PC should feel like hanging tools back up, one clear gap at a time.

## Signature element
The preview is a board of **shadow slots**. A shortcut already in the destination is a filled tile. A missing one is a dashed outline with its name inside. A conflict is a filled tile with a second outline offset behind it. `Restore` fills the outlines. The gap between here and done is a shape, not a log.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#AD430B` | `#FFB28A` | 5.1:1 light, 7.9:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 5.8:1 light, 9.8:1 dark |
| Tint: selected or signature background | `#FFEDE3` | `#402619` | Included in the accent row |

Orange marks the slots that this action will fill. Present tiles are neutral; conflicts add the system caution icon and a written reason.

## Layout and type
- Source and destination sit side by side with an arrow between, so direction is never in doubt.
- Below: the board, 96 px tiles in a wrapping grid, with a list view switch for large sets and screen readers.
- A count line states the plan: `14 to copy · 3 already there · 1 conflict`.
- The action repeats the number: `Copy 14 shortcuts`.

## States and motion
- Empty: a board of blank outlines and `Choose where your shortcuts are backed up.`
- Copying: each outline fills as its bytes are verified, not when copying starts.
- Conflict: never resolved automatically; the tile opens both versions' details.
- Motion: a 140 ms fill per tile, capped so 100 tiles do not take longer than the copy.

## Voice
- Say `copy`, never `move` or `clean`.
- `3 are already there and were left alone.`
- Warn once, plainly: `Only restore backups you made yourself.`

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Burnt orange tile; a two by two grid of rounded squares, three solid near-white, one only a thick light-orange outline. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#AD430B`, `#FFB28A` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Top-down photo-real paper model of a pegboard with painted tool outlines, most tools hung, two outlines empty, crisp daylight, orange accents. Accent color close to `#AD430B`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: two-by-two board with one outlined empty slot.

## Avoid
- Brooms, sparkles and other cleaning images
- Tiles that look like live, launchable icons
- Implying that icon positions are restored

## Design acceptance
- Users state what will change before pressing the button, with no mistakes, from the board alone.
- Filled, missing and conflicting slots differ by shape, not only color.
- The list view carries every fact on the board.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
