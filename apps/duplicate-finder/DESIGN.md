# Photo Rescue design system

> **The contact sheet.** Signature: match marks. Hue: film-edge blue.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Before anyone reused a memory card, they checked the contact sheet. This app is that check: every photo from the new import laid out in order, with a mark showing whether the archive already has it. It should feel like a light table: dim room, bright evidence, no hurry to delete.

## Signature element
Photos sit in a **contact sheet** in capture or file order with small edge numbers. Each frame carries a **match mark** on its film edge: two joined squares for an identical file in the archive, one open square for not found, a question mark for unreadable. The sheet can be filtered to open squares, which is the real job: what would I lose?

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#00628A` | `#7CCFFF` | 5.9:1 light, 8.0:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.7:1 light, 10.0:1 dark |
| Tint: selected or signature background | `#E2F4FD` | `#15303D` | Included in the accent row |

Blue is for film edges and selection. Photo areas sit on neutral gray (`#F3F3F3` / `#202020`) so the interface never tints how a picture looks.

## Layout and type
- Folders on top, joined by a sentence: `Is everything in [Import] already in [Archive]?`
- Summary answers it first: `1,204 found · 38 not found · 2 unreadable`.
- Frames are 160 px wide, real aspect ratio, never cropped.
- Where a thumbnail cannot be decoded, show name, type and size in the same frame.

## States and motion
- Empty: a blank sheet with edge numbers and the question above it.
- Scanning: frames fill in order; the count of files read is exact.
- Not found: worded with scope, `not found in the 8,112 archive files that could be read`.
- Motion: match marks appear without animation. Photos never move under the pointer.

## Voice
- Careful and unhurried: `38 photos were not found in this archive.`
- Never `safe to delete`.
- Say `identical file`, not `duplicate photo`; edits and bursts are different things.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Deep blue tile; a three-frame vertical film strip, two frames solid near-white and one only a light-blue outline, notches along one side. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#00628A`, `#7CCFFF` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Overhead view of a glowing light table in a dark room with a strip of blank translucent frames and a loupe at the edge, cyan-blue glow, wide negative space. Accent color close to `#00628A`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: film strip with one highlighted frame.

## Avoid
- Trash cans or any delete imagery
- The stock picture glyph with mountain and sun
- Invented people in generated photos shown as if they were user photos

## Design acceptance
- Users answer `what is missing from my archive?` from the first screen without scrolling.
- No wording or color suggests deletion.
- 1,000 frames scroll without blocking input on the reference PC.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
