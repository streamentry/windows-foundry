# Marketplace Delivery Converter

Status: prototype; no signed installer, release approval or competitive benchmark. Its own delivery gate is measured below on 400 synthetic files; XnConvert and Caesium have not been compared.

## Implemented slice
Batch JPEG delivery: enter source folder, separate output parent, maximum width/height and max KB. Read top-level JPEGs only; preserve aspect ratio, never upscale, use fresh encoder, iterate quality candidates from 0.95 down to 0.45, verify actual output bytes and dimensions, write only compliant outputs to a new unique directory without overwrite. Report every failure. Cancellation stops further writes, previously completed files remain. No promise about perceived image quality, marketplace-specific policy, exact canvas size, alpha, other formats, or metadata stripping until verified on Windows. Orientation is delegated to Windows imaging and must be qualified against fixtures.

## Pending
Exact canvas/padding, transparent input, color/profile and metadata verification, naming patterns, saved contracts, compliant delivery manifest, more formats, user-selectable quality floor and batch benchmark.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/18-batch-converter.md). This is a bounded working slice, not the full V2 specification. Windows builds, launch, AOT, accessibility, real fixtures, localization, original assets, installer/signing and actual competitive/user evidence must be recorded before promotion. No account, backend, default telemetry, entitlement or release.

## Delivery gate, measured (2026-12-16)
The brief's gate says: every output marked PASS meets the contract, at least 95% of feasible inputs are converted, and originals stay byte-identical.
- **Fixture.** `tests/BatchConverter.Tests/Fixtures/make-delivery-fixture.ps1` builds 200 synthetic labelled files per seed:
  - 70 photos, 800–5000 px;
  - 30 EXIF-rotated (orientations 3, 6, 8), each with a red block that must end up top-left;
  - 30 high-entropy noise images;
  - 20 already smaller than the limits;
  - 20 PNGs named `.jpg`;
  - 15 truncated JPEGs;
  - 15 over 30 MP.
- **Run.** `drive-and-verify.ps1` runs the **real app through UI Automation** with a contract of at most 1600×1600 and 300 KB.
- **Independent check.** Every PASS output is verified with GDI+, a different decoder: dimensions, bytes, no upscaling, aspect within 1 px, no leftover EXIF orientation, upright (red block top-left). It also hashes originals before and after.

| 200 files per seed | Previous build (seed 7) | **This change, seed 7** | **This change, fresh seed 11** |
|---|---|---|---|
| Outputs marked PASS that break the contract | **15** (every truncated JPEG was delivered) | **0** of 120 | **0** of 120 |
| Feasible inputs converted (photos, EXIF, small) | 120 / 120 | 120 / 120 | 120 / 120 |
| EXIF-rotated outputs upright | 30 / 30 | 30 / 30 | 30 / 30 |
| Originals changed | 0 | 0 | 0 |
| Files written but not marked PASS | 0 | 0 | 0 |
| Time for 200 files | 10.3 s | 10.5–11.1 s | 10.5 s |

**Found and fixed.**
- **Truncated JPEGs.** Windows imaging decodes a truncated JPEG without an error and fills in the missing rows, so damaged photos were delivered as compliant. `JpegCheck` now rejects a JPEG with no end marker after its image data ("the file is damaged or incomplete").
- **Rounding.** The free side was rounded down (2162×3785 → 913×1600). It is now rounded to nearest (914×1600), still inside the contract.
- **Skip reasons.** "Not JPEG or over 30 MP" is now two separate, specific reasons.
- **Size hints.** When the byte limit can't be met at quality 0.45, the result says what would fit, using a verified trial encode: "FAIL — over 300 KB even at quality 0.45 at W×H; it would fit at about W′×H′. No output written." Nothing is resized without your decision.
- **Accessibility.** The Convert batch button now has an accessible name (the UIA drive found it unnamed).

**Negative results and limits.**
- All 30 noise images fail at 1600 px / 300 KB, which is correct for this contract.
- The fixture is synthetic. Not covered: CMYK, progressive, ICC profiles, camera trailers after the end marker, and real marketplace contracts (minimum sizes, exact canvas).
- XnConvert and Caesium were not installed or compared, so no speed or quality claim against them is made.

`foundry check batch-converter`: 0 warnings, 6/6 tests (3 new: rounding, truncated/non-JPEG detection, scaling).