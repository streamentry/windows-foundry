# QuietBar Travel design system

> **The night horizon.** Signature: horizon line. Hue: deep indigo.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
On a night flight the cabin is dark and one thin line of light says where you are. QuietBar is that line: present, level and silent until something needs you. It should be the quietest thing on the desktop.

## Signature element
All readings hang from one **horizon line**. When everything is normal the line is flat and values rest just above it in quiet text. A reading that needs action lifts above the line, gains weight and says what to do (`Battery 18% · plug in within 25 min` only when an estimate exists). Attention is shown by position and weight, so a glance answers `is anything wrong?` before any number is read.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#3F4DA6` | `#B0BAFF` | 6.4:1 light, 7.6:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 7.4:1 light, 9.2:1 dark |
| Tint: selected or signature background | `#ECEEFF` | `#24284A` | Included in the accent row |

Indigo is for the line and the one lifted reading. Normal readings stay neutral. Keep the area of light pixels low in dark theme.

## Layout and type
- One row, 40 px high when compact; the full window shows the same order with detail below each value.
- Order: time, battery, processor, memory. It never reshuffles.
- Time is the largest, in Segoe UI Variable Display with tabular figures. Nothing shifts width as numbers change.
- The pause control and `Sampling every 2 seconds` sit at the trailing end: the app accounts for its own cost.

## States and motion
- Unknown: `Battery unknown`, resting on the line; never zero.
- Paused: the line becomes dashed and values show the time they were read.
- No battery: the slot is removed, not disabled.
- Motion: a reading lifts once over 200 ms. No pulsing, scrolling or live graphs by default.

## Voice
- Few words: `Plugged in`, `62%`.
- Only speak when there is an action.
- Call the CPU value `sampled`, because it is.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Deep indigo tile; one thick pale horizontal line across the lower third with one solid light-indigo disc resting on it slightly right of center, nothing else. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#3F4DA6`, `#B0BAFF` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Minimal night landscape seen from altitude: one long band of faint light on a curved horizon, deep indigo sky, film grain, almost empty. Accent color close to `#3F4DA6`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: a low horizon line with one disc resting on it.

## Avoid
- Gauges, speedometers and neon system-monitor looks
- Aeroplanes, suitcases and globes
- Any animation while nothing has changed

## Design acceptance
- In a 1-second glance, users correctly answer whether something needs attention.
- Values never cause layout shift from 0 to 100%.
- The design adds no timer or redraw beyond the data sample.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
