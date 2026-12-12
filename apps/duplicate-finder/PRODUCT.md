# Photo Rescue

Status: prototype; no signed installer, release approval or competitive benchmark.

## Implemented slice
Read-only comparison of two distinct, non-overlapping local folders. Top-level JPEG/PNG/HEIC/RAW/photo/video files only; hash with SHA-256, check file metadata before/after reading, group byte-identical candidates, show incoming files present or missing from successfully scanned archive. Never delete, rename, move, upload or infer visual similarity.

## Safety and constraints
Explicit folder paths, bounded file count, cancellation, no reparse-point traversal, inaccessible/changed files reported. Missing means no match in the successfully scanned scope, not proof that a photo is absent everywhere. Hash equality is a strong candidate, not byte-for-byte confirmation; no destructive action. Recursive import, byte verification, metadata/derivative grouping, quarantine and restore remain pending.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/08-duplicate-finder.md). This is a bounded working slice, not the full V2 specification. Windows builds, launch, AOT, accessibility, real fixtures, localization, original assets, installer/signing and actual competitive/user evidence must be recorded before promotion. No account, backend, default telemetry, entitlement or release.
