# Bug Report Capsule design system

> **The specimen card.** Signature: completeness pins. Hue: specimen magenta.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
A naturalist's specimen card has the same fields every time: what, where, when and how it was found. That is why a stranger can use it a century later. A bug report deserves the same card. This app should make a complete report feel collected, not filled in.

## Signature element
The preview is the **specimen card**, live beside the form, exactly as the receiving engineer will see it. Along its top are four **completeness pins**: steps, expected, actual and environment. A pin goes in when its field has content; an open hole names what a reader would have to ask. Pins never block copying: they show the follow-up question before it is asked.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#96307F` | `#FFA6E6` | 6.0:1 light, 7.9:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.9:1 light, 9.7:1 dark |
| Tint: selected or signature background | `#FCEAF7` | `#3D2036` | Included in the accent row |

Magenta is for pins and the copy button. The card is neutral paper, so it looks the same when pasted into any tracker.

## Layout and type
- Form on the left, card on the right, equal width. Under 840 px the card becomes a second step.
- Steps are a numbered list: Enter adds the next step.
- Expected and actual sit side by side, because the bug is the difference between them.
- The card shows rendered Markdown; a toggle shows the source.

## States and motion
- Empty: a blank card with its four holes and the title field focused.
- Copied: the button says `Copied` for 2 seconds. The report stays.
- Environment: always empty until the user types. A hint gives an example and asks for a check for private details.
- Motion: a pin sets in 120 ms, once.

## Voice
- Ask like a helpful colleague: `What did you do just before it happened?`
- Honest: `Nothing is collected or hidden for you. Check it before sharing.`
- Never `submit`; this app only copies.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Deep magenta tile; a pale tilted card with a big light-pink round pin at its top corner, card otherwise having one dark solid bar. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#96307F`, `#FFA6E6` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Museum drawer of blank specimen cards, each held by a magenta-headed pin, precise grid, soft overhead light, one card raised slightly. Accent color close to `#96307F`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: tilted card with one pin and one bar.

## Avoid
- Cartoon bugs, beetles and warning triangles
- Camera icons before capture exists
- Redaction imagery that suggests automatic redaction in this version

## Design acceptance
- Reports written with the card get fewer follow-up questions than a blank template in the product's user test.
- The preview matches the copied Markdown exactly.
- Pins announce state as text: `Expected behavior: missing`.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
