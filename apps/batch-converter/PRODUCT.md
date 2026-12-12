# Marketplace Delivery Converter

Status: prototype; no signed installer, release approval or competitive benchmark.

## Implemented slice
Batch JPEG delivery: enter source folder, separate output parent, maximum width/height and max KB. Read top-level JPEGs only; preserve aspect ratio, never upscale, use fresh encoder, iterate quality candidates from 0.95 down to 0.45, verify actual output bytes and dimensions, write only compliant outputs to a new unique directory without overwrite. Report every failure. Cancellation stops further writes, previously completed files remain. No promise about perceived image quality, marketplace-specific policy, exact canvas size, alpha, other formats, or metadata stripping until verified on Windows. Orientation is delegated to Windows imaging and must be qualified against fixtures.

## Pending
Exact canvas/padding, transparent input, color/profile and metadata verification, naming patterns, saved contracts, compliant delivery manifest, more formats, user-selectable quality floor and batch benchmark.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/18-batch-converter.md). This is a bounded working slice, not the full V2 specification. Windows builds, launch, AOT, accessibility, real fixtures, localization, original assets, installer/signing and actual competitive/user evidence must be recorded before promotion. No account, backend, default telemetry, entitlement or release.
