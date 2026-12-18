# 10. Bilingual Technical Dictation

State: session glossary with term review implemented (2026-12-15) and benchmarked on Windows desktop recogniser output (English TTS voices only): held-out voice 6% fewer term errors before user action (gate not met), 37% fewer retyped corrections, 0 wrong automatic changes. 2026-12-17: fixed whisper-cli's ANSI corruption of the Vietnamese prompt; on 170 held-out whisper Small sentences, 30% (Zira) and 25% (David) fewer term errors before user action than a conservative bound of the better path of a test-only port of Handy 0.10.3's custom-word rule, 0-1 retyped terms vs 10-12, 0 wrong automatic changes. Handy itself not run (no microphone); no Vietnamese audio, real-speaker or timing result. See apps/local-dictation/PRODUCT.md. Reviewed 2026-12-12. Original product identity: local-dictation.

## Target customer
Vietnamese/English engineers and professionals

## Verified baseline
OpenWispr supports offline multilingual models, dictionary hints and clipboard/direct insertion; Handy ecosystem also offers custom-word handling and multiple models.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://github.com/Kinolog76/OpenWispr
- https://github.com/pupontech/Handy-Dictionary

## Job and proposed advantage
Dictate a bilingual technical message with correct names, identifiers and punctuation, then correct it faster than typing.

## Complete minimum workflow
Hardware-qualified local model presets, opt-in session glossary, mixed-language test suite, inline alternatives for uncertain terminology, safe preview/insertion to original target only or copy fallback. Never transmit audio or silently switch to cloud. No always-on listening.

## Comparative benchmark and release gate
Consented/synthetic 200 utterances with EN/VI code-switch, names and identifiers; compare current Handy/OpenWispr using equivalent glossary. >=20% fewer terminology errors or 30% less correction time; no wrong-target paste in focus-change tests; report p95 latency and memory by hardware.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: Vietnamese English mixed voice typing Windows offline; technical dictation.

Free basic offline dictation and correction; $19.99 or $29.99 for domain glossary/profile tools; no paywall on privacy.

## Stop condition
Stop if representative speakers prefer typing or existing local tools match.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
