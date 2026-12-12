# API Regression Capsule

Status: prototype; no signed installer, release approval or competitive benchmark.

## Implemented slice
Compare two explicitly pasted JSON response samples for field additions/removals, type changes and value changes. Local deterministic tree comparison, JSON Pointer paths, input/node/depth limits, reject duplicate object keys. Values are not rendered in reports; key names can themselves be sensitive, so review before sharing. No network, proxy, credential storage, TLS interception or execution.

## Pending
Explicit sanitized HAR import/export, configurable schema invariants, deterministic replay, fixture persistence and automated test generation.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/16-dev-proxy.md). This is a bounded working slice, not the full V2 specification. Windows builds, launch, AOT, accessibility, real fixtures, localization, original assets, installer/signing and actual competitive/user evidence must be recorded before promotion. No account, backend, default telemetry, entitlement or release.
