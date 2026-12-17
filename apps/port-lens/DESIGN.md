# Port Doctor design system

> **The harbour board.** Signature: berth diagram. Hue: harbour slate.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
A harbour master answers one question all day: is that berth free, and if not, whose ship is it? A port is a berth. This app puts the answer on one board, in plain words, with the evidence chalked beside it. It should feel steady and weatherproof.

## Signature element
The **berth diagram** draws the requested port as one berth across each address that matters: the exact address, the IPv4 wildcard and the IPv6 wildcard. An occupied berth holds a hull labelled with process and PID. The user's request waits outside it, so the conflict is visible as two hulls for one space. Unknown berths are drawn in fog (a dotted outline) with the reason.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#43607A` | `#AFCBE6` | 5.7:1 light, 8.0:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.5:1 light, 10.2:1 dark |
| Tint: selected or signature background | `#EAF1F7` | `#22303D` | Included in the accent row |

Slate is for the requested berth and main action. Occupied is neutral and solid, because using a port is not an error. Only the verdict sentence may carry a caution icon.

## Layout and type
- The question reads as a sentence: `Can I [listen on TCP] port [3000] at [127.0.0.1]?`
- The order is verdict, berth diagram, evidence table. The full endpoint list is a second tab.
- Ports and PIDs use tabular figures; addresses use Cascadia Mono.
- Snapshot age sits beside the verdict with `Refresh`.

## States and motion
- Empty: three open berths and the question with 3000 filled in.
- Free: `Nothing in this snapshot holds port 3000.` Always tied to the snapshot.
- Stale: after 30 seconds the age is emphasized; the verdict is not silently refreshed.
- Motion: none on refresh except changed rows, which get a 1-second outline.

## Voice
- Direct: `node.exe (PID 4120) is listening there.`
- Separate `seen` from `possible`: two headings, never mixed.
- No kill-process language and no blame.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Slate blue tile; one thick pale U-shaped dock seen from above with a single light-blue pointed hull inside it, clear gaps. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#43607A`, `#AFCBE6` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Aerial view of a minimal harbour at dawn with three stone berths, one plain vessel moored, slate-blue water, fog at the edges, geometric composition. Accent color close to `#43607A`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: one pointed hull inside a square dock.

## Avoid
- Anchors, ship's wheels and network plugs
- Radar sweeps and hacker maps
- Red for every port in use

## Design acceptance
- Users name the process that blocks a port within 5 seconds of the verdict.
- Unknowns are visible in the diagram, not only in a footnote.
- The berth diagram reads as a short list to Narrator in verdict order.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
