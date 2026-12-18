# Private ClipBox design system

> **The slip that shortens.** Signature: expiry edge. Hue: faded rose.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Most clipboard tools promise to remember everything. This one promises to forget. Each snippet is a paper slip laid in a tray, and its edge visibly shortens until it is gone. The user should feel relief: nothing is here that they did not put here, and nothing will stay.

## Signature element
Each snippet has an **expiry edge**: a 3 px bar down its leading side whose height is the share of life left. The remaining time is also written in words (`12 min left`). In the last minute the bar changes from solid to dashed. Nothing needs to be opened to know what will vanish next, and the default sort is soonest to expire.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#A92F50` | `#FF9DB2` | 5.7:1 light, 7.2:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.5:1 light, 8.7:1 dark |
| Tint: selected or signature background | `#FFEBEF` | `#3D2128` | Included in the accent row |

Rose belongs to the expiry edge and the keep button. Do not tint snippet text: content must stay neutral and readable.

## Layout and type
- Compact window, 420 × 640, that works snapped beside an editor.
- Top: one add field with name and lifetime. Middle: search. Below: slips, 2 lines of preview each.
- Snippet bodies use Cascadia Mono at 13 px so code and spaces are honest.
- `Clear all` stays visible in the footer next to the storage statement.

## States and motion
- Empty: an empty tray and `Nothing is being watched. Paste something to keep it for a while.`
- Copied: the slip says `Copied` for 2 seconds in place; no toast.
- Expired: the slip folds out of the list in 150 ms and focus moves to the next slip.
- Failure to protect a copy is shown on the slip, and the copy does not happen.

## Voice
- Plain about limits: `In memory only. Other apps can still read what you copy.`
- Use `keep for 30 minutes`, not `save`.
- Never say `secure`, `vault` or `encrypted` for this version.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** A single paper slip standing in a shallow tray, its top-right corner cut at a steep diagonal, as if time has trimmed it. Rose slip, dark tray. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#A92F50`, `#FF9DB2` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Macro paper-craft scene: a few blank slips in a ceramic tray, each a different height, warm morning light and long soft shadows. No writing on the slips. Accent color close to `#A92F50`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: paper slip with one steep diagonal cut, standing in a shallow tray.

## Avoid
- Padlocks, shields and vault doors
- The standard clipboard-with-clip glyph
- Countdown animation that ticks every second

## Design acceptance
- From the list alone, a user picks the next snippet to expire without reading times.
- With motion off, expiry is still clear from words and bar height.
- Adding a snippet takes the keyboard only: type, Tab, Enter.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
