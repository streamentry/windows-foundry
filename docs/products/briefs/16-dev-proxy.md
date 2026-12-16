# 16. API Regression Capsule

State: contract drift and sanitized HAR capsule implemented; 100 synthetic pairs 50/50 caught, 0/50 false alarms vs git diff 50/50 false alarms; 0/180 planted secrets exported (apps/dev-proxy/PRODUCT.md, 2026-12-16). Mockoon not run; no real captures or timed tasks. Reviewed 2026-12-12. Original product identity: dev-proxy.

## Target customer
Developers maintaining third-party API integrations

## Verified baseline
Mockoon already supports proxy forwarding and creates mock routes from requests/responses.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://mockoon.com/docs/latest/server-configuration/proxy-mode/
- https://mockoon.com/docs/v9.9.0/logging-and-recording/auto-mocking-and-recording/

## Job and proposed advantage
Convert one approved development response into a portable, deterministic, secret-free regression test and detect contract drift.

## Complete minimum workflow
Import explicit fixture or local HAR; default deny export of sensitive headers/fields; editable redaction preview, request matcher, schema and invariants, offline replay, diff against a second approved fixture, language-neutral JSON + executable test recipe. Loopback-only; no TLS interception in MVP.

## Comparative benchmark and release gate
100 synthetic fixture pairs with optional fields, changed types, pagination and seeded tokens; >=95% material contract change detection, zero seeded secrets in exported sanitized artifacts, deterministic replay; compare Mockoon plus existing test framework.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: turn HAR into API regression test offline; compare JSON API responses.

Free import/replay/redaction and export; $29.99 reusable scenario packs and batch contract comparison.

## Stop condition
Hold if customer-specific test generation outweighs reusable demand.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
