# Bilingual Dictation

Status: prototype; no production release. One synthetic comparison against a port of Handy's custom-word rule on the same whisper output (below); no real-speaker, timing or Vietnamese result, so no competitive advantage is claimed.

## Implemented slice
Explicit local WAV-file transcription through an independently installed, user-trusted whisper.cpp whisper-cli.exe and local GGML model. User selects executable, model, WAV, language (auto/en/vi) and optional vocabulary prompt. Fixed argument list, no shell, no automatic downloads or cloud fallback, bounded output and cancellation/timeout. Temporary plaintext transcript is read and removed on a best-effort basis; cleanup failure is surfaced. No microphone, global hotkey, automatic insertion, bundled model, verified EN/VI code-switch accuracy or external executable sandbox.

## Session glossary and term review (2026-12-15)
One term per line (`Term = how it is said; another way`). After transcription, or on any pasted text with **Check terms**:
- Only a span of two or more words that matches how a term is said is fixed automatically ("cube control" → kubectl, "Nguyen Van An" → Nguyễn Văn An). **Undo automatic fixes** returns the engine text exactly.
- Single words and sound-alikes are suggestions with a reason, never applied silently, because "Jason" or "sentry" is often meant literally. Accept (Ctrl+Enter or double-click) or Dismiss.
- **Correct selection and remember**: select misheard words, pick the term. The correction is suggested next time and fixed automatically only after a second confirmation (a single sloppy correction rewrote later sentences in the benchmark).
- An empty vocabulary hint is filled from the glossary terms (whisper `--prompt`, 500 characters).
- **Open** / **Save with learned corrections**: a plain UTF-8 .txt file on this PC (`Term <- what the recogniser wrote (confirmed N)` lines keep learned corrections and their counts). Written through a temporary file; an existing file is replaced only if it is a saved glossary, so notes or other text files are never overwritten. Nothing is uploaded or saved automatically.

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

| Same whisper Small output, 115 term occurrences per voice | Zira | David |
|---|---|---|
| Whisper alone (no vocabulary help): terms wrong | 47 | 48 |
| Handy path A, custom-word correction on whisper alone: terms still wrong + wrong replacements to undo | 31 + 4 = **35** manual fixes | 32 + 3 = **35** |
| Handy path B / whisper with glossary prompt: terms wrong, all retyped | **24** | **23** |
| **App** (prompt + glossary): wrong after automatic fixes | 20 | 14 |
| **App**: one-action accepts + retyped | 10 + **10** | 9 + **5** |
| App wrong automatic changes / automatic changes on control sentences | 0 / 0 | 0 / 0 |

- Terminology errors before any user action: app 20 vs 24 (17% fewer, below the brief's 20%) and 14 vs 23 (39% fewer) against the better Handy path; 43% and 60% fewer than path A.
- Terms retyped: app 10 vs 24 (58% fewer) and 5 vs 23 (78% fewer); the rest are one-action accepts. This is an action count, not measured correction time.
- Handy path A's wrong replacements all hit control sentences: "graph in" → Grafana, "the report" → Terraform (equal Soundex T616), "jury" → Jira, and "sentry" → Sentry on Zira. "Jason" is not corrected to JSON (Soundex J250 vs J500).
- Unrelated suggestions: 11 per voice (the user dismisses or ignores them).
- Negative results: Zira misses the 20% error gate; the speech is synthetic English TTS, not real speakers or Vietnamese; Handy was not run end to end; no latency, memory or time-on-task comparison. `WhisperBenchmarkTests` asserts only safety (0 wrong automatic changes, 0 on control sentences, bounded noise, never more to retype than whisper alone) and logs the numbers.

The user must install and verify the official engine and model themselves. Selecting an executable authorizes it to run with the current user's permissions; its behavior is not controlled or guaranteed by this app. Do not use an untrusted executable or model. Official CLI reference: https://github.com/ggml-org/whisper.cpp/blob/master/examples/cli/README.md (flags checked 2026-12-12).

## Pending
Pin and verify official native binaries/models for x64/ARM64, license/redistribution review, secure explicit model downloads, consent-based microphone recording and target-safe insertion, Vietnamese/code-switch corpus with consented speakers, end-to-end Handy run on the same audio (needs a working microphone or Stereo Mix, which is a sound-settings change for the owner), OpenWispr comparison, timed corrections, real offline/accuracy/latency tests and robust process cleanup qualification.

## Evidence gate
See [V2 brief](../../docs/products/briefs/10-local-dictation.md). Test source does not prove execution. Qualify Windows build, real integration and accessibility, both AOT architectures, installer/signing, localization, original assets and comparative outcomes before release. No account, backend, telemetry or payment gate.
