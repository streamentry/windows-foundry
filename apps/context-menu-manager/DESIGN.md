# Explorer Doctor design system

> **The exploded menu.** Signature: menu anatomy strip. Hue: verdigris.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
A right-click menu looks like one object but is assembled from many parts by many publishers. This app takes it apart the way a technical drawing does: every part pulled out, labelled and still in order. The feeling is a well-lit workbench, not an emergency room.

## Signature element
The **menu anatomy strip** redraws the user's context menu as a vertical stack in which each entry is one layer. Selecting a layer slides it 16 px out of the stack and opens its evidence: publisher, scope, entry type and registry location. When real timings exist, layer thickness shows measured cost. Until then every layer has the same thickness and the strip says `Not timed`.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#0A6666` | `#62D3CF` | 5.9:1 light, 7.5:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.7:1 light, 9.6:1 dark |
| Tint: selected or signature background | `#E0F5F4` | `#163333` | Included in the accent row |

Verdigris marks the selected layer and its evidence only. Unknown publishers use neutral hatching, never red: unknown is not guilty.

## Layout and type
- Three regions: scope filter, anatomy strip, evidence panel. The strip stays visible while evidence scrolls.
- Paths and CLSIDs use Cascadia Mono, wrap at separators and have a copy button.
- Group by what the user right-clicks (file, folder, background), then by publisher.
- Under 800 px, evidence opens below the selected layer.

## States and motion
- Empty or filtered to nothing: say which roots were read and how many entries exist.
- Loading: layers appear in registry order; counts update politely.
- Not covered: a permanent last layer, `Modern packaged entries are not included`, so the gap is part of the picture.
- Motion: one 160 ms slide for selection; instant with reduced motion.

## Voice
- Evidence first: `Registered by 7-Zip for all files.`
- `Present` never means `slow`. Say `Not timed` until it is measured.
- No alarm words: avoid `infected`, `bloat`, `junk`.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Deep teal tile; three thick slanted parallel plates floating apart in axonometric view, the middle one bright teal. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#0A6666`, `#62D3CF` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Exploded axonometric drawing of layered enamel plates floating apart in exact alignment, one plate drawn forward, pale background, engineering-drawing calm. Accent color close to `#0A6666`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: three floating slanted plates with the middle one slid out.

## Avoid
- Stethoscopes, red crosses, pills or doctors
- The Windows or Explorer folder icon
- A health score or percentage

## Design acceptance
- A user finds which publisher added a given entry in under 10 seconds.
- Nothing on screen suggests a cause when no timing exists.
- The strip is a real list for Narrator: position, name, publisher, scope.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
