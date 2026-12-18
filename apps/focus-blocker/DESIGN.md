# Intentional Focus design system

> **The thread back.** Signature: next-action line. Hue: dusk mauve.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
Attention wanders; that is not a failure. In a maze you need only a thread back to where you were. This app keeps one sentence in view, the thing you chose to do next, and a thin thread that shows the session. It should feel like a kind friend who says nothing.

## Signature element
The **next-action line** is the interface. The user's own sentence is set large (28 px) in the middle of the window, with a single thread under it that shortens from the trailing end. Time is secondary and can be hidden. Coming back to the window puts the sentence first, so returning costs one glance.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#6B5278` | `#D9BFE6` | 5.8:1 light, 8.3:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.7:1 light, 10.2:1 dark |
| Tint: selected or signature background | `#F4EDF7` | `#33283A` | Included in the accent row |

Mauve is for the thread and one button. Everything else is neutral and low contrast in area, though never in text. There is no red, not even when time is up.

## Layout and type
- One centered column, at most 560 px wide. Nothing else competes.
- Before: one question and a duration. During: sentence, thread, `Pause`, `End`. After: `What next?` with the old sentence offered again.
- Compact mode keeps only sentence and thread.
- Generous space: at least 48 px around the sentence, and it wraps rather than truncates.

## States and motion
- Empty: the question itself, `What will you do next?`, with the cursor in the field.
- Paused: the thread stays still and says `Paused`. No count of pauses is shown.
- Time's up: the thread ends and the question returns. No alarm unless the user turned it on.
- Check-in (implemented 2026-12-17): a switch to a listed app raises this window above it, never full screen, and shows `You planned to`, the user's sentence at 28 px, `Back to it` (the one mauve button) and `Stay 5 minutes`. Nothing counts down and nothing is locked. It is announced to screen readers when it appears.
- Motion: the thread moves in steps of at least one second; with reduced motion it updates each minute.

## Voice
- Quiet and adult: `Time's up. Carry on, or choose something else.`
- No praise, streaks, scores, guilt or exclamation marks.
- Never claim better productivity or health.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Dusk mauve tile; one thick pale ring with a single gap at the upper right and a solid light-mauve dot just inside the gap on its way back in, must not look like a power button. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#6B5278`, `#D9BFE6` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** A single thread lying in a loose curve across heavy mauve paper, ending beside a small smooth stone, evening light, very empty. Accent color close to `#6B5278`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: open ring with a dot returning through the gap.

## Avoid
- Tomatoes, targets, rockets, lotus figures and brains
- Streak flames, badges and charts
- Full-screen takeovers or anything that feels like a lock

## Design acceptance
- After an interruption, users restate their next action within 2 seconds of returning.
- The window is usable and calm at 200% text size.
- Nothing on screen judges the user in any state.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
