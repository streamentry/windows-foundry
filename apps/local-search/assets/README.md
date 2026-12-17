Release requires original icon, actual localized screenshots and documented attribution. No placeholder marketing assets.

## Document Finder icon
| File | Purpose |
| --- | --- |
| `icon.svg`, `icon-small.svg` | Vector source: 32 px and larger, and 16-24 px |
| `icon.ico` | 16, 20, 24, 32, 40, 48, 64 and 256 px; the small drawing is used up to 24 px |
| `icon-256.png`, `icon-1024.png` | Transparent exports |
| `icon-concept-codex.png` | Chosen Codex concept at 512 px, kept for provenance; do not ship |

- **Tool and date:** Codex CLI 0.178.0-alpha.5, built-in image generation, 2026-12-17.
- **Prompt (direction a, chosen):** dark olive green tile; three thick near-white horizontal text bars, the middle one covered by a wide slanted chartreuse highlighter stroke running past both ends.
- **Shared style sent with it:** app icon artwork, one rounded-square tile filling most of the frame on a plain pure white background, one idea, very bold flat geometric shapes readable at 16 pixels, large clear gaps, no text, letters, numbers, gradients, gloss, shadows, texture or fine detail, at most three colors. Colors: #4C6900, #BADB5E, near-white.
- **Rejected:** b looked like a crossed-out document; c read as a divide sign.
- **Edits (Claude Code):** Redrawn as vector with exact palette colors. Middle text bar removed so the stroke stands alone; stroke made thicker.
- **Checked by:** Claude Code viewed ICO frames from 16 to 256 px on one of light, dark or black, next to all 17 other new icons. Owner review pending.
- **Similarity check:** compared by eye with the other Windows Foundry icons only. Incumbent icon comparison and trademark search not done; required before release.
- **Wired in (2026-12-17):** embedded in the exe, set as the window icon by `shared/AppIcon.cs`, and exported from `icon-1024.png` to `../store/assets/` at the sizes the pending MSIX packager reads (44, 50, 150 and 310x150). Window icon seen in the running x64 build.
- **Not done:** not checked on every background, and not checked in the real taskbar or Start menu.
