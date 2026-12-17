# Marketplace Delivery Converter design system

> **The go/no-go gauge.** Signature: contract gauge. Hue: kraft ochre.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
A workshop gauge answers one question: does this part fit? This app does the same for images. The client's limits are the gauge, and each file either passes through or shows exactly where it catches. The screen should feel like a tidy packing bench: calm, measured and finished when the box is closed.

## Signature element
Every file row carries a **contract gauge**: three short tracks for width, height and file size, each with a fixed notch at the limit. The measured value fills towards the notch. A pass stops short of it; a failure crosses it and prints the overshoot (`+38 KB`). The same gauge, larger, sits beside the limit fields, so the user learns to read it before the batch runs. It replaces reading three numbers per row with one glance.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#875600` | `#F2B84B` | 5.6:1 light, 7.4:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.2:1 light, 9.6:1 dark |
| Tint: selected or signature background | `#FFF3DC` | `#3A2E17` | Included in the accent row |

Use ochre for the gauge fill, the primary button and nothing else. A failed track uses the system critical color plus the printed overshoot.

## Layout and type
- Left column, 320 px: source, output, then the contract (width, height, size). Right: results list with gauges. Below 720 px wide, stack them with the contract first.
- Summary bar above results: `42 passed · 3 need attention`. Failures sort first.
- Numbers use tabular figures and right alignment so limits and results line up.
- One primary action, `Convert batch`. It becomes `Open delivery folder` when every file has finished.

## States and motion
- Empty: the large gauge with the current limits, plus `Choose a folder of JPEGs`.
- Running: rows settle one by one in file order; progress names the current file. `Stop` says that finished files stay.
- Partial: the delivery is never called complete while any file fails.
- Motion: a gauge fills once in 180 ms as its file is verified. No loop or celebration.

## Voice
- Speak like a careful packer: `Fits. 1200 × 900, 412 KB.`
- Say `fits your limits`, never `marketplace approved`.
- Failure: `Still 38 KB over at the lowest quality allowed. Not written.`

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Ochre tile; a thick pale square ring with one notch in its top edge and a smaller solid golden square centered inside. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#875600`, `#F2B84B` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Cut-paper still life of a packing bench: kraft parcels of different sizes beside one precise metal gauge, soft side light, wide empty area on the left for a headline. Accent color close to `#875600`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: notched square gauge with a smaller square inside.

## Avoid
- Shopping carts, price tags or marketplace logos
- Green ticks as the only sign of success
- Before/after beauty shots that imply better image quality

## Design acceptance
- A first-time user can say which limit a failed file broke within 3 seconds, from the row alone.
- Gauges read correctly in grayscale and in high contrast.
- Narrator reads one sentence per row: name, result, broken limit and overshoot.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
