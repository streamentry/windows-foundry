Release requires original icon, real localized screenshots and attribution; no placeholder marketing assets.

## Project Recovery icon
| File | Purpose |
| --- | --- |
| `icon.svg`, `icon-small.svg` | Vector source: 32 px and larger, and 16-24 px |
| `icon.ico` | 16, 20, 24, 32, 40, 48, 64 and 256 px; the small drawing is used up to 24 px |
| `icon-256.png`, `icon-1024.png` | Transparent exports |
| `icon-concept-codex.png` | Chosen Codex concept at 512 px, kept for provenance; do not ship |

- **Tool and date:** Codex CLI 0.178.0-alpha.5, built-in image generation, 2026-12-17.
- **Prompt (direction a, chosen):** dark moss tile; three smooth stacked stones, wide at the base, the top one slightly offset and bright moss green, the lower two near-white, clear gaps between stones.

Shared style sent with it: app icon artwork, one rounded-square tile filling most of the frame on a plain pure white background, one idea, very bold flat geometric shapes readable at 16 pixels, large clear gaps, no text, letters, numbers, gradients, gloss, shadows, texture or fine detail, at most three colors. Colors: #48652F, #B7D69A, near-white.
- **Rejected:** b (two stones) read as pebbles, not a cairn; c (stones with path) blurred at 16 px.
- **Edits (Claude Code):** Redrawn as vector with exact palette colors and even gaps; larger stones for 16-24 px.
- **Checked by:** Claude Code viewed the ICO frames at 16, 24, 32, 48 and 256 px on light, dark and black backgrounds. Owner review pending.
- **Similarity check:** compared by eye with the other two new icons and the written silhouettes in docs/DESIGN_SYSTEM.md. Incumbent icon comparison and trademark search not done; required before release.
- **Wired in (2026-12-17):** embedded in the exe, set as the window icon by `shared/AppIcon.cs`, and exported from `icon-1024.png` to `../store/assets/` at the sizes the pending MSIX packager reads (44, 50, 150 and 310x150). Window icon seen in the running x64 build.
- **Not done:** not checked in the real taskbar or Start menu.
