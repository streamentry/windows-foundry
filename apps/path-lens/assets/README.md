Original app icon, localized screenshots, source and attribution are required before release. No borrowed branding or placeholder marketing images.

## Command Doctor icon
| File | Purpose |
| --- | --- |
| `icon.svg`, `icon-small.svg` | Vector source: 32 px and larger, and 16-24 px |
| `icon.ico` | 16, 20, 24, 32, 40, 48, 64 and 256 px; the small drawing is used up to 24 px |
| `icon-256.png`, `icon-1024.png` | Transparent exports |
| `icon-concept-codex.png` | Chosen Codex concept at 512 px, kept for provenance; do not ship |

- **Tool and date:** Codex CLI 0.178.0-alpha.5, built-in image generation, 2026-12-17.
- **Prompt (direction a, chosen):** App icon. One thick vertical railway track line that splits into two near the top; the left branch is solid and continues to the top, the right branch is cut short. Jade route, pale siding, on a dark enamel rounded-square tile filling most of the frame. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (#00694F, #63DBB8 and one near-white neutral), generous margin, plain pure white background outside the tile, no text, letters, gradients, gloss, shadow or fine detail.
- **Rejected:** b (three stations) blurred at 16 px; c (bent route and separate stub) read as broken lines.
- **Edits (Claude Code):** Redrawn as vector with exact palette colors and a clear gap before the side branch; thicker strokes for 16-24 px.
- **Checked by:** Claude Code viewed the ICO frames at 16, 24, 32, 48 and 256 px on light, dark and black backgrounds. Owner review pending.
- **Similarity check:** compared by eye with the other two new icons and the written silhouettes in docs/DESIGN_SYSTEM.md. Incumbent icon comparison and trademark search not done; required before release.
- **Wired in (2026-12-17):** embedded in the exe, set as the window icon by `shared/AppIcon.cs`, and exported from `icon-1024.png` to `../store/assets/` at the sizes the pending MSIX packager reads (44, 50, 150 and 310x150). Window icon seen in the running x64 build.
- **Not done:** not checked in the real taskbar or Start menu.
