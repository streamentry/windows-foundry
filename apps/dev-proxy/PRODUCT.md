# API Regression Capsule

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. Contract-drift checking and secret-free HAR capsules are implemented and measured below against `git diff`; Mockoon has not been run.

## Core job and incumbents
Turn one approved API response into a portable, secret-free regression check, and tell a developer whether a new response breaks the contract, without drowning them in value changes. Incumbents:
- **Snapshot or diff review**: Jest/Verify snapshots, `git diff` of saved responses.
- **Mockoon**: records requests and responses into mock routes.

## Implemented slice
- **Check contract.** Compares shape, not values.
  - Breaking: removed required fields, fields missing from some items, type changes and fields that became null.
  - Notes: added fields.
  - Ignored: changed values, array lengths (pagination), key order, and fields that were already optional in the baseline (absent from some baseline items).
  - Empty arrays are not read as removals.
  - The report lists JSON Pointer paths and kinds only, never values.
- **Import first JSON response** from a local HAR file. Base64-encoded bodies are decoded; compressed bodies are not supported.
  - Headers and cookies are never imported.
  - Body values under sensitive names (password, token, secret, session, cookie, auth, key, OTP, card…) are replaced. So are credential-shaped strings anywhere (JWT, Bearer/Basic, `sk_live_`, `ghp_`, `xox*-`, AWS key IDs) and e-mail addresses.
  - Replacements keep the JSON kind, so the contract is unchanged.
- **Export sanitized capsule**: request method, URL with every query value replaced, status, content type and sanitized body.
  - Before writing, and again after reading the saved file back, it checks that none of the removed values is present: header and cookie secrets, sensitive query values, body secrets.
  - If any is present, nothing is saved.
  - JSON is written without escaping `+`, `&` and similar characters, so escaping can't hide a value from the check.
- Local only. No proxy, TLS interception or credential storage; the only network use is anonymous usage statistics (off in Settings).

## Measured: 100 response pairs and 20 HAR files (2026-12-16)
**Fixtures** come from `tests/DevProxy.Tests/Fixtures/make-api-fixtures.py` (seed 16), all synthetic: order-list responses with optional fields, nested objects, pagination and a planted access token in every body.
- 50 pairs have a material change: required field removed (item or top level), nested field removed, id/price/flag/tags type changed, now null, field missing from some items, array turned into object.
- 50 pairs have none: values changed, different page length, keys reordered, optional field absent, field added.
- 20 HAR files hold 180 planted secrets: Bearer header, `X-Api-Key` header, request cookie, `Set-Cookie`, `api_key` query, JWT access token, refresh token, password and e-mail in the body. Half of them are base64 bodies.

**This app**, driven through its real UI with UI Automation by `drive-api.ps1`:

| | Material changes caught | False alarms on non-material pairs | Time for 100 pairs | Planted secrets in saved capsules or on screen |
|---|---|---|---|---|
| API Regression Capsule | **50/50** | **0/50** | 13.4 s (UI automation, including pasting) | **0 of 180**; 20/20 capsules saved |
| `git diff --no-index` 2.56.1, raw files | 50/50 | **50/50** | 4.9 s, then 3,593 changed lines to read | n/a: stores raw responses, token included in 100/100 baselines |
| `git diff`, keys sorted (as a normalizing snapshot sees them) | 50/50 | **50/50** | 4.9 s, then 3,123 changed lines | same |

(`compare-git-diff.ps1`.) Snapshot or diff review flags every pair, because live responses always differ in values. Finding the 50 real breaks means reading about 3,100–3,600 changed lines; this app names each break and stays silent on the other 50.

**Bugs found by the drive and fixed:**
- **Export blocked:** export re-sanitizes the on-screen baseline, which recorded the `[REDACTED]` placeholder as a removed secret. The leak check then refused every export, failing closed with nothing saved. Sanitizing is now idempotent, with a test.
- **Escaping hid values:** default JSON escaping (`&` as `\u0026`) could hide a secret containing `+` or `&` from the substring leak check. Output is now unescaped, with a test proving such a value is caught.

**Limits and honesty notes:**
- **Fixture bias:** fixtures and checker were written by the same author, so this is not independent evidence. Real API captures have not been tried.
- **Mockoon not compared:** Mockoon 9.x was not run; its CLI needs Node.js, which is not installed, and its recorder is a GUI. Mockoon records responses but has no contract-drift check, so the expected comparison is "Mockoon plus a snapshot test", which behaves like the `git diff` rows. That is an inference, not a measurement.
- **Checks shape only:** it cannot see a value that changes meaning (for example a price unit), an enum gaining a new value, or a number range change. JSON Schema and OpenAPI contract tools can check those when a spec exists.
- **HAR import takes the first JSON response only.** No replay, matcher editing or second-fixture management yet.
- **Over-redaction:** a field named like `author` or `token_count` is redacted. Over-redaction never changes the contract, but it can hide useful example values.
- No timed tasks with developers; new strings are not localized.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/16-dev-proxy.md). `foundry check dev-proxy`: 0 warnings, 19/19 tests. UIA drive: 0 unnamed buttons or text boxes. Windows builds, AOT, accessibility review, real captures, localization, original assets, installer/signing and user evidence must be recorded before promotion. No account, entitlement or release, and no backend beyond anonymous usage statistics (on by default, off in Settings).
