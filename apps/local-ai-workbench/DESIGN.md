# Document Change Evidence design system

> **The proofreader's margin.** Signature: twin margin. Hue: blue pencil.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Proofreaders marked changes in blue pencil because it was clear to people and invisible to the press. This app marks what changed between two versions and leaves the text itself untouched. It should feel like a good editor's desk: two pages, one pencil, no opinions.

## Signature element
A **twin margin** runs between the versions. Each change is a blue bracket that joins the exact old lines to the exact new lines, with both line numbers on it. Pure additions open from a single point, as do removals, so the bracket's shape tells the story. Brackets are the navigation: step through them and both pages align at that change.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#1D5CB8` | `#9DC5FF` | 5.6:1 light, 7.9:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.4:1 light, 9.7:1 dark |
| Tint: selected or signature background | `#E8F1FF` | `#1B2C45` | Included in the accent row |

Blue is for brackets and the current change. Added and removed text also use underline and strikethrough, so the diff works without color.

## Layout and type
- Two pages with equal width and the margin between. Line numbers stay visible.
- Document text uses Segoe UI Variable Text at 14/22 px, up to 72 characters per line; a toggle switches to Cascadia Mono.
- Long unchanged passages fold to `118 unchanged lines`.
- A change list on demand: number, old line, new line, reviewed state.

## States and motion
- Empty: two blank pages headed `Previous version` and `New version`.
- No difference: `No differences in 412 lines.`
- Too large: name the limit and what was not compared. Never show a partial result as complete.
- Motion: aligned scrolling over 150 ms; brackets do not draw themselves.

## Voice
- Report, do not interpret: `Line 48 was removed.`
- Never `important change`, `risk` or legal meaning.
- Keep AI words out: this version is a deterministic comparison.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Deep blue tile; two pale pages side by side, a thick light-blue link stroke going from high on the left page to lower on the right page. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#1D5CB8`, `#9DC5FF` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Two large sheets of blank cream paper side by side on a dark desk, a blue pencil lying exactly in the gap, directional light, editorial photography look. Accent color close to `#1D5CB8`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: two pages joined by one stepped link.

## Avoid
- Robots, brains, sparkles and chat bubbles
- Red and green as the only difference markers
- Scales, gavels or other legal imagery

## Design acceptance
- For any change, both original line numbers are visible without another action.
- All change types are recognizable in grayscale and high contrast.
- F8 steps through all changes and Narrator reads old line, new line and kind.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
