# reference-counter

Status: prototype; not approved for distribution.

The starter demonstrates Unicode-aware text counting. Replace the reference behavior with a validated product job before shipping a new app.

Acceptance: count user-perceived text elements; handle empty input and emoji; work offline; keyboard accessible; no file upload; anonymous usage statistics on by default with a Settings switch.

Release evidence: pending Windows x64/ARM64 execution, UI accessibility, installer, signing, upgrade and rollback. No claims of completed QA.

## Localization pilot (2026-12-18)
The canary is the first app with its text in resources: `Strings/en-US/Resources.resw` (source) and `Strings/qps-ploc` (pseudo-locale for QA, not a shipped language). Window title, heading, text box label and the live count come from resources; the count is formatted with the current culture.

Verified on this PC (Windows 11, x64) with the Native AOT build from `foundry.py publish reference-counter --rid win-x64 --version 0.1.0`, read through UI Automation:
- Windows default (English): "Reference Counter", "Text counter", "Text", "1,234 characters" after 1,234 characters.
- `FOUNDRY_UI_LANGUAGE=qps-ploc`: every string, including the accessible names, switched to the pseudo-locale.
- `FOUNDRY_UI_LANGUAGE=de-DE` (no German resources): fell back to English as intended.

Not verified: ARM64, MSIX packages, a right-to-left or CJK locale, and Narrator itself. No real translation exists yet; supported locales: en-US only.

