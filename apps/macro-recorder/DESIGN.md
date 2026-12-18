# Reliable Checklist Macro design system

> **The interlock key.** Signature: interlock step. Hue: brick.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Railway and factory interlocks release the next key only when the last step is truly done. This app brings that calm certainty to a desktop checklist: the right window must be in place before a step can be completed. It should feel solid and mechanical, slow on purpose and never clever.

## Signature element
Each step is an **interlock**: a row with a socket on its trailing edge. The socket is open while the target is unverified, filled when the observed window matches and barred when it does not, with the mismatch written out (`Expected Invoice – Edit, saw Invoice – View`). Only a filled socket enables `Mark done`. The current step is large; the others stay compact.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#8A4733` | `#F0B49E` | 6.0:1 light, 7.9:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.9:1 light, 9.6:1 dark |
| Tint: selected or signature background | `#FAECE7` | `#3A2620` | Included in the accent row |

Brick is for the current step and filled sockets. A mismatch uses a barred shape, the caution icon and words. Avoid green: verified is a state, not a reward.

## Layout and type
- A narrow window (400 px) that docks beside the app being worked in.
- The current step sits at a fixed height, so the button never moves between steps.
- Target identity is one readable line; process details open on demand.
- `Stop` is always visible in the same corner and Esc reaches it.

## States and motion
- Empty: `Write the first step, then choose the window it belongs to.`
- Capturing: a plain 3-2-1 countdown that says what will be read.
- Mismatch: the list stops. There is no `skip anyway` beside it.
- Motion: the socket fills in 120 ms after verification, never before.

## Voice
- Instructional: `Switch to the target window, then verify.`
- State the limit: `You perform every action. Nothing is replayed.`
- Say `matches` and `does not match`, not `success` and `error`.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Brick brown tile; a thick pale square plate with one notch in its edge and a bold peach key shape turned 45 degrees in its center. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#8A4733`, `#F0B49E` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Detailed still of a heavy cast-metal interlock panel with three keyholes, one key turned, brick-red enamel and worn steel, museum-catalogue lighting. Accent color close to `#8A4733`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: slanted key on a square plate with one notch.

## Avoid
- Record dots, play triangles and robot arms
- Suggesting that actions are automated
- Auto-advancing steps

## Design acceptance
- No tested sequence lets a step complete while its socket is open or barred.
- A user explains why a step is blocked using only its row.
- The window is fully usable at 400 × 600 and 200% scale.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
