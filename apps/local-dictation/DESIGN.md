# Bilingual Dictation design system

> **Two voices, one weave.** Signature: language weave. Hue: brass.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
People who live in two languages change thread mid-sentence and the cloth stays whole. This app treats the mix as normal, not as an error to fix. The transcript is the cloth and the switch points are where threads cross. It should feel warm, like a radio with a good speaker.

## Signature element
A thin **language weave** runs under the transcript: two strands, one per language, and the active one on top for each passage. Glossary terms appear as small knots. Where the engine gives no language for a passage, the strands run level and say `Not identified`. It shows at a glance where to check names and switches, the places where mistakes gather.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#6A6000` | `#DDD04F` | 5.7:1 light, 8.4:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.3:1 light, 10.8:1 dark |
| Tint: selected or signature background | `#F8F4D3` | `#323014` | Included in the accent row |

Brass is for the weave and knots. The two strands differ by line style (solid and double), not by hue, and neither language is given the `main` color.

## Layout and type
- The transcript is the hero: 18/30 px, up to 68 characters, with line height that fits Vietnamese stacked marks.
- Setup (engine, model, audio, language) folds into one line once valid: `whisper.cpp · medium · Auto`.
- The trust checkbox sits directly above the button it enables.
- Glossary is a side list, one term per line.

## States and motion
- Empty: `Choose an audio file to transcribe on this PC.`
- Running: elapsed time and `Stop`. Show a percentage only if the engine reports one.
- Result: always headed `Review before you use it`.
- Motion: passages appear whole, not typed letter by letter. No fake waveform.

## Voice
- Speak to both languages equally; localize examples instead of translating them.
- Honest: `The engine runs with your permissions.`
- Never promise accuracy or `perfect` transcription.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Dark brass olive tile; two thick ribbons, one yellow brass and one near-white, crossing once in the middle and leaving as one aligned parallel pair. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#6A6000`, `#DDD04F` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Close-up of handwoven cloth in which brass and ivory threads swap dominance halfway across, shallow depth of field, warm light. Accent color close to `#6A6000`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: two ribbons crossing once, then running side by side.

## Avoid
- Microphones, sound waves and speech bubbles
- National flags for languages
- A pulsing listening indicator when nothing is being recorded

## Design acceptance
- Vietnamese marks such as `ế`, `ự` and `ỗ` never clip at 100–200% scale.
- Users find the first language switch in a one-minute transcript in under 5 seconds.
- The weave has a text equivalent for screen readers.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
