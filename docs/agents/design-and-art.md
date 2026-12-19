# Design, icons and store art

> Load on demand: before any UI, icon, logo, illustration, store art, screenshot or visible copy change. Part of the agent contract; the core rules in [AGENTS.md](../../AGENTS.md) always apply.

## Design system and original art
Every app must look and feel like its own product while behaving like a native Windows app.
- Each app has `apps/<slug>/DESIGN.md`. Read it and docs/DESIGN_SYSTEM.md before any UI, icon, store art or copy change, and update it in the same PR when the design changes. `foundry validate` fails without it.
- It must be excellent, not a filled-in form: one idea taken from the app's core job, a signature element that makes that job faster or clearer, its own palette with measured contrast, layout, states, motion, voice, logo and art brief, things to avoid and testable acceptance. If it would still make sense with another app's name on it, rewrite it.
- Keep identities distinct. Check the registry in docs/DESIGN_SYSTEM.md before choosing a hue, logo silhouette or signature element, and add the new app's row.
- Create logos, icons, illustrations and store art with the Codex agent's built-in image generation, using the brief in DESIGN.md. Other agents (including Claude Code) delegate this step to Codex. If Codex image generation is unavailable, record the asset as missing; do not substitute stock art, clip art, emoji, another generator or a generic placeholder.
- Explore at least three different logo directions, then choose by legibility at 16, 24, 32 and 48 px, in light, dark and high contrast, next to the other apps' icons. Refine the choice and export clean transparent PNG and multi-size ICO files; redraw it as vector when small sizes blur.
- Never put private data, user files, secrets or third-party logos, characters or living artists' names in a prompt. Do not generate text inside images; set real, localizable text separately. Store screenshots must be real captures of the shipping build, never generated.
- Save final assets in `apps/<slug>/assets/` and record the prompt, tool, date, edits, reviewer and similarity check for each in `assets/README.md`. An image is not done until someone has looked at it at its real sizes.
- Use native Fluent icons for commands. Art must never replace a label, carry meaning alone, slow startup or push the core task off the first screen.

## Product-specific design and store art

- Every app, game and suite activity needs its own design direction. Document the audience, visual reference, signature interaction, screen hierarchy and one unconventional choice that improves the job or play. Define typography and scale, contrast, spacing, controls, icons, illustration, feedback, motion and reduced motion. Reuse engines, accessibility primitives and platform conventions. Keep suite navigation predictable while giving each activity its own visual logic.
- Review first use, active work or play, completion, interruption, error and return on real target devices. Hide names, logos and color in side-by-side captures. If reviewers cannot recognize the product by layout and behavior or explain why the design helps, revise it. Benchmark time to first useful action and unaided completion against the leading alternative. Reject novelty that harms readability or recovery.
- Art-direct an original icon, screenshot sequence and every applicable banner, feature graphic, preview and promotional crop. Lead with the real outcome or playable moment, then show the distinctive interaction and a verified benefit. Use current build captures with realistic synthetic data. No invented UI, generic device mockups, placeholder art, copied trade dress or unsupported claims.
- Review each localized asset at search-thumbnail and full size, on narrow and wide surfaces. Check focal point, legibility, safe crops, contrast, text expansion and consistency with the shipped experience. Retain editable sources, rights, build ID and approved exports. Compare conversion and first-task completion after changing one asset at a time.
