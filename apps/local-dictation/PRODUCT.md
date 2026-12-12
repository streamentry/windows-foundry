# Bilingual Dictation

Status: prototype; no production release or measured competitive advantage.

## Implemented slice
Explicit local WAV-file transcription through an independently installed, user-trusted whisper.cpp whisper-cli.exe and local GGML model. User selects executable, model, WAV, language (auto/en/vi) and optional vocabulary prompt. Fixed argument list, no shell, no automatic downloads or cloud fallback, bounded output and cancellation/timeout. Temporary plaintext transcript is read and removed on a best-effort basis; cleanup failure is surfaced. No microphone, global hotkey, automatic insertion, bundled model, verified EN/VI code-switch accuracy or external executable sandbox.

The user must install and verify the official engine and model themselves. Selecting an executable authorizes it to run with the current user's permissions; its behavior is not controlled or guaranteed by this app. Do not use an untrusted executable or model. Official CLI reference: https://github.com/ggml-org/whisper.cpp/blob/master/examples/cli/README.md (flags checked 2026-12-12).

## Pending
Pin and verify official native binaries/models for x64/ARM64, license/redistribution review, secure explicit model downloads, consent-based microphone recording and target-safe insertion, glossary UX, real offline/accuracy/latency tests and robust process cleanup qualification.

## Evidence gate
See [V2 brief](../../docs/products/briefs/10-local-dictation.md). Test source does not prove execution. Qualify Windows build, real integration and accessibility, both AOT architectures, installer/signing, localization, original assets and comparative outcomes before release. No account, backend, telemetry or payment gate.
