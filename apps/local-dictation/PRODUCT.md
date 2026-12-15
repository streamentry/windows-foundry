# Bilingual Dictation

Status: prototype; no production release or measured competitive advantage.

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

The user must install and verify the official engine and model themselves. Selecting an executable authorizes it to run with the current user's permissions; its behavior is not controlled or guaranteed by this app. Do not use an untrusted executable or model. Official CLI reference: https://github.com/ggml-org/whisper.cpp/blob/master/examples/cli/README.md (flags checked 2026-12-12).

## Pending
Pin and verify official native binaries/models for x64/ARM64, license/redistribution review, secure explicit model downloads, consent-based microphone recording and target-safe insertion, whisper and Vietnamese/code-switch corpus with consented speakers, comparison with Handy/OpenWispr using the same glossary (needs owner approval to install), real offline/accuracy/latency tests and robust process cleanup qualification.

## Evidence gate
See [V2 brief](../../docs/products/briefs/10-local-dictation.md). Test source does not prove execution. Qualify Windows build, real integration and accessibility, both AOT architectures, installer/signing, localization, original assets and comparative outcomes before release. No account, backend, telemetry or payment gate.
