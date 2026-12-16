# Marketplace Delivery Converter

Status: prototype; no signed installer, release approval or competitive benchmark. Its own delivery gate is measured below on 412 synthetic files, head to head with Caesium CLT 1.5.0 and NConvert 7.315 (the command-line engine of XnConvert).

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
- XnConvert and Caesium were not compared in this first pass; Caesium is compared in the next section.

`foundry check batch-converter`: 0 warnings, 6/6 tests (3 new: rounding, truncated/non-JPEG detection, scaling).
## Head to head with Caesium (2026-12-16)
Caesium CLT 1.5.0 (winget `SaeraSoft.CaesiumCLT`) ran on the same files with the same contract: `--max-size 300000 --long-edge 1600 --no-upscale`. Its `--format jpeg` option makes it fail every JPEG with no reason given, so it was left out. The same independent GDI+ checks were applied to every file each tool wrote, plus a new 12-image set of 34–50 MP photos (half EXIF-rotated): `make-delivery-fixture.ps1 -Large`, `verify-folder.ps1`.

| Per 200-file set (seed 7 / fresh seed 11) | **This app** | Caesium CLT 1.5.0 |
|---|---|---|
| Files delivered that break the contract or are damaged | **0 / 0** | 65 / 64 |
| • EXIF-rotated photos delivered sideways | **0 / 0** | 30 / 29 (orientation tag stripped, pixels not rotated) |
| • Truncated JPEGs delivered as fine | **0 / 0** | 15 / 15 |
| • PNGs named `.jpg` written as PNG with a `.jpg` name | **0** (skipped, says why) | 20 / 20 |
| Photos, rotated and small images delivered correctly | **120 / 120 both** | 90 / 91 |
| 34–50 MP photos delivered correctly (12-image set) | **12 / 12** | 6 / 12 (rotated ones sideways) |
| High-entropy (noise) images under 300 KB | 4 / 30 (marked low quality; the other 26 fail with a size that fits) | **30 / 30** |
| JPEG quality reached on ordinary photos | ≈95 | **≈99** |
| Time, 200 files | **12.4–13.2 s** (through the UI) | 39–45 s |
| Says what went wrong | per file | reported **[Success]** for all 200 |

**Changes made to close Caesium's leads.**
- **Large photos.** Photos over 30 MP (up to 120 MP) are now scaled while decoding, so memory stays bounded, instead of being skipped. If the decoded size isn't exactly what was asked for, the file fails rather than being written.
- **Lower quality.** Quality now continues below 0.45, down to 0.25. A PASS below 0.45 is flagged "low quality: check it before you upload".

**Where Caesium is still better.** Its encoder fits more quality into each byte: about quality 99 on photos where this app reaches 95, and 30/30 noise images where this app manages 4/30 at the same estimated quality of about 25. Closing that gap needs a different JPEG encoder than Windows imaging, and the platform's package policy doesn't allow adding one. This is an accepted trade-off: every file this app delivers is correct, and it says what would fit when one can't be made to.

`foundry check batch-converter`: 0 warnings, 7/7 tests. XnConvert itself has no command-line mode; its engine is compared below as NConvert.
## Head to head with NConvert, XnConvert's engine (2026-12-16)
XnConvert 1.118 can only be driven through its window. Its maker ships the same engine as **NConvert 7.315**, a command-line tool (`NConvert-win64.zip` from download.xnview.com, 9.9 MB, signed by Pierre-Emmanuel Gougelet; free for non-commercial use). Settings used:

`-out jpeg -ratio -rtype lanczos -rflag decr -resize longest 1600`

NConvert has no file-size limit for JPEG, so two setups were scored (`Fixtures/run-nconvert.ps1`):
- **Preset:** one pass at quality 85.
- **Loop:** a script retrying quality 95 → 25 until the file is 300 KB or less, deleting the output if none fits. This is NConvert at its best.

`-jpegtrans exif` was tried first and dropped: it is lossless-only, so it skips the resize, crops to a block boundary and keeps the rotation tag. Without it, NConvert keeps the EXIF orientation tag, so viewers still show photos upright. My first two runs were mis-configured (an output-name pattern and that flag) and were discarded.

This change also makes the app deliver **PNG contents** (for example a PNG saved as `.jpg`) as a real JPEG. PNGs with any transparent pixel are skipped with "choose a background colour first", never silently flattened.

| Per 200-file set (seed 7 / fresh seed 11) | **This app** | NConvert loop | NConvert preset (q85) |
|---|---|---|---|
| Files delivered that break the contract or are damaged | **0 / 0** | 15 / 15 (every truncated JPEG; it prints "Corrupt JPEG data" but exits with success) | 45 / 45 (also 30 noise images over 300 KB) |
| Photos, rotated and small images correct | 120 / 120 both | 120 / 120 both | 120 / 120 both |
| PNGs named `.jpg` delivered as real JPEG | 20 / 20 both | 20 / 20 both | 20 / 20 both |
| Photos over 30 MP (15 per set, plus the 12-image large set) | all correct | all correct | all correct |
| Noise images under 300 KB | 4 / 30 | 4 / 30 | 0 / 30 (all over the limit) |
| Time, 200 files | 13.5–15.8 s (through the UI) | 43–46 s | **10.6–11.5 s** |

**Transparency (10 PNGs named `.jpg`, 5 with transparent backgrounds).** NConvert turned every transparent background **black** (RGB 0,0,0) in both setups. This app converted the 5 opaque ones and skipped the 5 transparent ones with the reason.

**Honest summary.** NConvert matches this app on every image that can be delivered, and its one-pass preset is a little faster. The app's advantages:
- it never delivers a damaged photo (NConvert: 15 per set);
- it never turns a transparent background black;
- it meets the byte limit without a user-written script, saying what would fit when nothing does.

NConvert's advantages:
- it is a single fast command-line tool;
- its preset is about 25% faster.

`foundry check batch-converter`: 0 warnings, 8/8 tests.

## XnConvert 1.118 through its own window (2026-12-16)
Run once on the seed-7 set (200 files) through XnConvert's own window, driven with computer use, and scored with `Fixtures/verify-folder.ps1`.

**Settings, the best this job allows:**
- Resize: Fit 1600 × 1600, keep ratio, follow orientation, reduce only, Lanczos.
- Output: JPG quality 85, Optimize Huffman, keep metadata.
- XnConvert has no file-size target, so the 300 KB limit cannot be set.

| | **This app** | XnConvert 1.118 |
|---|---|---|
| Files delivered that break the contract or are damaged | **0** | 45 (15 truncated photos written as damaged JPEGs with no error shown; 30 noise images over 300 KB) |
| Photos, rotated, small, PNG-named-`.jpg` and >30 MP images correct | 120 / 120 | 120 / 120 |
| Time, 200 files | 13.5–15.8 s | 16 s (its own report) |

XnConvert's status log reported "200 of 200 files", with no warning for the truncated sources. Its result matches the NConvert preset above, as expected from the same engine.

**Not measured:**
- Transparency was not re-run in the window.
- The time to set the job up was not measured: that needs real users (see `docs/products/USER_STUDY_KIT.md`).

