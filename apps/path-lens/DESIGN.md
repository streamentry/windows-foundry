# Command Doctor design system

> **The signal box.** Signature: resolution route. Hue: signal jade.

Status: partly implemented (2026-12-17). The command-first layout, the two answers (open terminal and new terminal), "Predicted" basis lines and the route as a monospace text list are in the app; the drawn route line, jade palette, motion and diff view are not. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
A signal box shows every track, and which one the next train will take. Typing `python` is the same: many candidates, one route. This app lights the route Windows is predicted to take and shows the sidings it passed. It should feel like an enamelled diagram: clear, flat and authoritative about what it can see.

## Signature element
The **resolution route** draws PATH as one line with a stop for each directory, in order. The typed command travels down it: stops without a match are small ticks, the first match is a filled station and later matches are open stations labelled `shadowed`. Duplicates and empty entries show on the line itself. The winner and the reason are visible together.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#00694F` | `#63DBB8` | 5.9:1 light, 7.8:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.7:1 light, 10.1:1 dark |
| Tint: selected or signature background | `#DDF6EE` | `#14352C` | Included in the accent row |

Jade is for the live route and the winning station. Problems on the line use shape (a break, a doubled tick) plus a label.

## Layout and type
- The command field comes first: the question is `which one runs?`, not `show my PATH`.
- The route is vertical because order matters and paths are long. Each stop is one line with its scope (process, user or system).
- All paths use Cascadia Mono 13 px with middle truncation and full text on focus.
- The proposal is a side-by-side diff: current order and proposed order.

## States and motion
- Empty: the line with its real stops and `Type a command to see where it resolves`.
- Not found: the line ends in an open buffer, `No match in 34 directories`.
- Predicted versus observed: a fixed label, with a dashed route for predictions and a solid one for pasted observations.
- Motion: the route lights in 200 ms at most, whatever its length.

## Voice
- Explain in order: `Runs from C:\Python312 because it comes first.`
- `Predicted` until a shell confirms it.
- Never promise a fix; say `proposed change`.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** One thick vertical track that splits into two near the top; the left branch is solid and continues, the right is cut short. Jade route, pale siding on dark enamel. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#00694F`, `#63DBB8` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Vintage enamel signal-box diagram reimagined as abstract flat geometry: pale lines on deep green, one route glowing, no letters or numbers. Accent color close to `#00694F`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: branching track with one route thrown.

## Avoid
- Stethoscopes and crosses
- Terminal prompts (`>_`) as the logo
- Magnifying lenses, despite the folder name

## Design acceptance
- Users name the winning executable and the reason within 5 seconds.
- Shadowed, missing and duplicate stops differ in grayscale.
- Predictions are never styled the same as observations.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
