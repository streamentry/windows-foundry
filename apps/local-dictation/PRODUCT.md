# Bilingual Dictation

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. One synthetic comparison against a port of Handy's custom-word rule on the same whisper output (below); no real-speaker, timing or Vietnamese result, so no competitive advantage is claimed.

## Implemented slice
Explicit local WAV-file transcription through an independently installed, user-trusted whisper.cpp whisper-cli.exe and local GGML model. User selects executable, model, WAV, language (auto/en/vi) and optional vocabulary prompt. Fixed argument list, no shell, no automatic downloads or cloud fallback, bounded output and cancellation/timeout. Temporary plaintext transcript is read and removed on a best-effort basis; cleanup failure is surfaced. No microphone, global hotkey, automatic insertion, bundled model, verified EN/VI code-switch accuracy or external executable sandbox.

## Session glossary and term review (2026-12-15)
One term per line (`Term = how it is said; another way`). After transcription, or on any pasted text with **Check terms**:
- Only a span of two or more words that matches how a term is said is fixed automatically ("cube control" → kubectl, "Nguyen Van An" → Nguyễn Văn An). **Undo automatic fixes** returns the engine text exactly.
- Single words and sound-alikes are suggestions with a reason, never applied silently, because "Jason" or "sentry" is often meant literally. Accept (Ctrl+Enter or double-click) or Dismiss.
- **Correct selection and remember**: select misheard words, pick the term. The correction is suggested next time and fixed automatically only after a second confirmation (a single sloppy correction rewrote later sentences in the benchmark).
- An empty vocabulary hint is filled from the glossary terms (whisper `--prompt`, 500 characters).
- **Open** / **Save with learned corrections**: a plain UTF-8 .txt file on this PC (`Term <- what the recogniser wrote (confirmed N)` lines keep learned corrections and their counts). Written through a temporary file; an existing file is replaced only if it is a saved glossary, so notes or other text files are never overwritten. Neither the glossary nor the text is uploaded, and nothing is saved automatically.

Benchmark (`GlossaryBenchmarkTests`, real recogniser output, not whisper): 240 utterances recorded by `Fixtures/make-asr-corpus.ps1` through the offline Windows desktop recogniser (en-US) from the Zira and David TTS voices: 100 utterances with 25 terms (identifiers and three Vietnamese names) plus 20 control sentences per voice. Settings were tuned on Zira only; David was scored once after that. Simulated user: accepts a suggestion only where the term was said, otherwise retypes the term over the misheard words (which the glossary learns).

| Voice | Term errors in recogniser output | Left after automatic fixes | Accepted with one action | Retyped | Wrong automatic changes | Automatic changes on control sentences | Unrelated suggestions |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Zira (tuning) | 101 of 115 | 76 (25% fewer) | 44 | 32 (68% fewer than retyping all) | 0 | 0 | 26 |
| David (held out) | 108 of 115 | 101 (6% fewer) | 33 | 68 (37% fewer) | 0 | 0 | 29 |

Negative results: on the held-out voice the brief's ">=20% fewer terminology errors" is **not** met; only the correction-effort proxy is (retyped corrections, not measured time). David's misrecognitions vary more between occurrences ("water will", "cougar knitted", "their heads" for Kubernetes), so learned forms rarely repeat. Phonetic thresholds above 0.15 produced wrong automatic changes once accepted suggestions were learned. During tuning, learning one-word corrections ("to" → Kafka, "law" → OAuth) was the largest source of false suggestions; learning is now limited to forms of four or more letters.

UI evidence: UI Automation drive of the built app (Debug x64) over a real recogniser sentence: 0 unnamed of 14 focusable controls; 2 automatic fixes plus 2 suggestions; undo restored the exact engine text; "Jason" dismissed and kept; "post gruss que EL" accepted as PostgreSQL; "Cuba Arnaz" corrected by selection to Kubernetes, suggested on the next sentence and fixed automatically on the third; editing the transcript clears stale suggestions; a malformed glossary line is reported. A second drive across three app restarts: a correction made in session 1 was saved, suggested ("made once") in session 2, accepted and saved, and applied automatically in session 3; saving over an existing notes.txt was refused with the file intact; no temporary files were left. The drive found an asynchronous TextChanged bug that wiped every review (fixed). Not verified: keyboard-only use with the window in front, screen reader output, whisper output, Vietnamese speech, real speakers, timing, incumbent comparison.

## Whisper output and Handy-style comparison (2026-12-17)
**Engine.** Official whisper.cpp build b5907 `whisper-bin-x64.zip` (GitHub release asset, SHA-256 `ecca07b2…db582b`, matches the published digest) and `ggml-small.bin` (Hugging Face ggerganov/whisper.cpp, SHA-256 `1be3a9b2…ea987b`, matches the published hash). Downloaded with owner approval to a scratch folder; not bundled or committed.

**Corpus.** `Fixtures/make-whisper-corpus.ps1` renders the same 240 sentences and voices as `asr-corpus.tsv` (Zira, David; 100 term sentences with 115 term occurrences plus 20 control sentences each) to 16 kHz WAV and runs whisper-cli with the app's own arguments (`-l en -nt -otxt`), once with no prompt and once with the glossary prompt hint (`Glossary.PromptHint`). Output: `Fixtures/whisper-corpus.tsv`, 25 minutes on CPU (Core i5-13420H). The glossary was not retuned for whisper, so both voices are new data for it.

**Handy baseline.** Handy 0.10.3 is installed on this PC but could not be run on the audio: it only takes live microphone input, and this PC's microphone is unplugged and Stereo Mix is disabled. Instead, Handy's custom-word rule from its MIT source (tag v0.10.3, `src-tauri/src/audio_toolkit/text.rs`) was ported as a test-only baseline (`HandyStyleCorrection`): 3-, 2- and 1-word groups, Levenshtein / length with a 0.3 factor on equal Soundex, default threshold 0.18, same 25 terms (Handy has no spoken forms). Its source shows that fuzzy correction is skipped when the model already received the words as vocabulary; which path Handy takes with Whisper Small was not verified, so both are reported. The port uses standard American Soundex; the exact variant in Handy's `natural` crate was not checked.

**Bug found and fixed (2026-12-17).** whisper-cli on Windows reads its arguments in the ANSI code page, so the glossary hint's Vietnamese letters arrived as "?" and whisper wrote "Ph?m Qu?c B?o" (72 "?" in the prompted column vs 30 genuine question marks without a prompt). `Transcription.AsciiPrompt` now sends the hint without diacritics ("Pham Quoc Bao"); the glossary turns that spoken form back into the written name. Regression test: `PromptIsSentWithoutDiacriticsBecauseWhisperCliReadsAnsiArguments`. Non-ASCII model or WAV paths likely hit the same limit (not tested).

**Held-out set.** Because the bug was found on the scored corpus, that corpus is now development data. `Fixtures/make-heldout-sentences.ps1` writes 85 new sentences per voice (new templates, new seed, 75 with terms and 10 control sentences with sound-alike words: jury, graph in, sentry, reddish, Jason, pie, engine…), written after the development set was scored; no setting was changed after scoring them. Output: `Fixtures/heldout-whisper.tsv` (18 minutes).

| Same whisper Small output | Held-out Zira (88 terms) | Held-out David (88) | Dev Zira (115) | Dev David (115) |
|---|---|---|---|---|
| Whisper alone: terms wrong | 34 | 36 | 47 | 48 |
| Handy path A (custom-word rule on whisper alone): still wrong + wrong replacements | 20 + 5 = 25 | 20 + 4 = 24 | 31 + 4 = 35 | 32 + 3 = 35 |
| Handy path B / whisper with the glossary prompt: wrong | 20 | 22 | 27 | 26 |
| Path B if every Vietnamese name had been right (conservative bound) | 10 | 12 | 12 | 11 |
| **App**: wrong after automatic fixes | **7** | **9** | 11 | 10 |
| **App**: one-action accepts + retyped | 7 + **0** | 8 + **1** | 10 + 1 | 9 + 1 |
| App wrong automatic changes / on control sentences | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 |

- Held out, terminology errors before any user action: 65% and 59% fewer than the better Handy path as measured; **30% and 25% fewer** even against the conservative bound. Both meet the brief's 20%. (Path B was measured with the ASCII prompt; Handy passes words in-process, so its Vietnamese names may be better, hence the bound.)
- Held out, terms retyped: 0 and 1, against at least 10 and 12. The rest are one-action accepts. Action counts, not measured time.
- Handy path A's wrong replacements, all on control sentences: "jury" → Jira, "graph in" → Grafana, "sentry" → Sentry, "reddish" → Redis, "the report" → Terraform (equal Soundex). "Jason" is not changed to JSON (Soundex J250 vs J500).
- Unrelated suggestions: 2 per voice on held-out, 11 on dev.
- Negative results and limits: before the fix, the dev Zira voice missed the 20% gate (20 vs 24). Speech is synthetic English TTS from two voices, not real speakers or Vietnamese audio; Handy was not run end to end; no latency, memory or time-on-task comparison. `WhisperBenchmarkTests` asserts safety only (0 wrong automatic changes, none on control sentences, bounded noise, never more to retype than whisper alone) and logs the numbers.

The user must install and verify the official engine and model themselves. Selecting an executable authorizes it to run with the current user's permissions; its behavior is not controlled or guaranteed by this app. Do not use an untrusted executable or model. Official CLI reference: https://github.com/ggml-org/whisper.cpp/blob/master/examples/cli/README.md (flags checked 2026-12-12).

## Pending
Pin and verify official native binaries/models for x64/ARM64, license/redistribution review, secure explicit model downloads, consent-based microphone recording and target-safe insertion, Vietnamese/code-switch corpus with consented speakers, end-to-end Handy run on the same audio (blocked 2026-12-17: Handy only takes live microphone input; this PC's microphone and Realtek output read unplugged, so Stereo Mix has nothing to capture, and the owner has no headphone or speaker jack device available now; Handy's model was therefore not downloaded), OpenWispr comparison, timed corrections, real offline/accuracy/latency tests and robust process cleanup qualification.

## Evidence gate
See [V2 brief](../../docs/products/briefs/10-local-dictation.md). Test source does not prove execution. Qualify Windows build, real integration and accessibility, both AOT architectures, installer/signing, localization, original assets and comparative outcomes before release. No account, backend, telemetry or payment gate.
