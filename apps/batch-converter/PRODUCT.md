# Marketplace Delivery Converter

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. Competitor runs (Caesium, NConvert, XnConvert) were recorded on an earlier build and have not been repeated on this one; see [Competitor comparison](#competitor-comparison-recorded-on-an-earlier-build-2026-12-16).

## Implemented slice (2026-12-15): verified delivery against a saved contract

**Contract.** The user declares a delivery contract and can save or load it as a versioned JSON file (`windows-foundry/delivery-contract@1`). Saving again increments the revision. Unknown keys are rejected, so a typo cannot silently drop a rule. The contract sets:
- maximum width and height;
- **Fit** (within the maximum) or **Pad** (exactly the maximum, content centred on a background colour);
- the minimum longest side of the content;
- the maximum decimal KB;
- the background used for transparency and padding;
- an output name pattern (`{name}`, `{index}`, `{index:000}`).

**Inputs.** JPEG, PNG, BMP, TIFF and GIF, plus WebP and HEIC when the Windows codec is installed. Top-level files only, at most 250 per batch.

**Pipeline**, using only built-in Windows imaging plus managed code:
1. Decode with EXIF orientation applied and colour-managed to sRGB.
2. Resize with a managed area-average filter. Images are never upscaled.
3. Flatten transparency onto the background colour and pad.
4. Search JPEG quality from 0.98 down to the 0.45 floor and keep the highest measured quality under the byte limit.
5. If even the floor does not fit, **reduce the content size step by step (×0.85), never below the contract's minimum**, and record the reduction.

Inputs smaller than the minimum are reported as INFEASIBLE and never upscaled.

**Verification.** Every output is checked by an **independent JPEG parser** (`JpegInspector`, managed, not the Windows codec):
- frame size;
- components (RGB or greyscale only);
- end marker;
- no EXIF, XMP, IPTC or comment;
- no embedded profile;
- byte count.

The check runs once before writing and again **after reading the file back from disk**. A failing file is never written, or is removed. Outputs go to a new directory with `CreateNew` and are never overwritten; a name collision fails. Originals are only opened for reading.

**Output folder.** Contains `delivery-manifest.csv` and `delivery-contract.json` (the exact contract used). The manifest lists:
- source and output SHA-256;
- result: PASS, FAIL, INFEASIBLE or SKIPPED;
- canvas and content size, bytes and quality;
- notes, with spreadsheet formulas neutralised.

It claims compliance with the declared rules only, not marketplace acceptance.

## Evidence (Windows 11 Pro 26200 x64)

**Synthetic benchmark** (`BatchConverter.WindowsTests`): 200 generated images written by the real Windows encoders. The mix:
- photo-like JPEG;
- high-entropy noise PNG;
- transparent product PNG;
- EXIF-rotated JPEG (orientations 3, 6 and 8);
- tiny images;
- panoramas and tall images;
- greyscale content;
- BMP, TIFF and GIF;
- sharp text.

Two contracts:
- Fit 1600 / 500 KB / minimum 500;
- Pad 1000×1000 white / 150 KB / minimum 400.

Results:

| Contract | PASS | Infeasible (too small) | PASS outputs violating contract or pixel truth | Feasible converted | Time |
|---|---|---|---|---|---|
| Fit 1600 / 500 KB / min 500 | 178 | 22 | **0** | 178/178 | ~71 ms/image |
| Pad 1000 white / 150 KB / min 400 | 178 | 22 | **0** | 178/178 | ~57 ms/image |

Pixel truth was checked on each decoded output:
- orientation markers in the correct corners;
- transparent areas equal to the background;
- padding equal to the background;
- aspect ratio preserved.

Originals were byte-identical afterwards (SHA-256). An impossible contract (3000×3000 / 40 KB / minimum 800 on noise) FAILS with the measured size, and nothing is written. These fixtures are self-authored.

**App drive** (UIA, release x64): 0 unnamed controls. Save, save again (revision 2), an invalid colour refused, and load all worked. Results on a four-image batch:
- the transparent PNG became 1000×1000 on white;
- the noise texture's content was reduced to 614 px to fit 150 KB;
- the 300 px thumbnail was reported INFEASIBLE;
- the manifest and contract were written, and the originals were unchanged.

**Negative results and fixes:**
- **The first benchmark run converted only 159/178 feasible images.** Quality alone at the 0.45 floor could not bring noise or sharp-text images under 500 KB at 1600 px. Fixed by content reduction down to the contract minimum.
- The first run also reported 22 violations. These were a harness bug: greyscale fixtures carry the markers as luminance.
- The WinRT encoder rejects `Gray8` input, so the "greyscale" fixtures are greyscale content in RGB files. A true 8-bit grey source file is not yet tested.
- A UIA drive from an STA PowerShell thread deadlocked on the first `SetValue`. It works from MTA. This is a harness issue, not an app issue.

## Damaged sources and the comparison fixture (2026-12-19)

Ported from the unmerged comparison branch `products/delivery-converter-verified` onto this pipeline. Only the evidence, the fixture scripts and the source cases were taken; that branch's second conversion path in the window code was not.

**Bug found in this pipeline and fixed.** Windows imaging decodes a truncated JPEG without an error and fills the missing rows. The output check only looked at the *output*, so a damaged photo became a clean, compliant JPEG marked PASS. A new regression test reproduced it before the fix: 2 of 2 truncated sources (40% and 90% of the file kept) were delivered. Every source with JPEG contents, whatever its name, is now parsed by `JpegInspector` before decoding. If the structure is incomplete, the result is FAIL: "Source JPEG is damaged or incomplete (…). No output written."

**New regression tests** (`BatchConverter.WindowsTests/SourceCaseTests.cs`, synthetic images from the Windows encoders):
- Truncated JPEG at 40% and 90%: FAIL with the reason, nothing written, source hash recorded.
- PNG contents named `.jpg`, opaque and transparent: delivered as a real JPEG. Transparent areas become the contract background (white), not black, and the product colour is kept.
- 8000×6000 (48 MP) photo stored sideways with EXIF orientation 6: delivered upright at 1600×1200.
- 9100×6800 (62 MP) source: refused with "60 megapixels" in the reason, nothing written.

**Fixture run on this build** (2026-12-19, Windows 11 x64, Native AOT release build driven through UI Automation, contract Fit 1600×1600 / 300 KB / minimum 0). The scripts are in `tests/benchmark/`: `make-delivery-fixture.ps1` makes the files and `drive-and-verify.ps1 -AllowReduction` drives the app. Each PASS file is checked with GDI+ (a different decoder) for dimensions, bytes, no upscaling, aspect ratio, no EXIF orientation tag and upright pixels. `-AllowReduction` accepts a smaller size with the same aspect ratio, because this pipeline shrinks content to meet the byte limit and records it.

| Per 200-file set | Seed 7 | Seed 11 |
|---|---|---|
| PASS outputs that break the contract or the pixel checks | **0** / 185 | **0** / 185 |
| Photos, EXIF-rotated (3/6/8), small, PNG-named-`.jpg`, 31 MP | 145 / 145 | 145 / 145 |
| Truncated JPEGs delivered | **0** / 15 (all FAIL with the reason) | **0** / 15 |
| Noise images delivered | 30 / 30, all reduced (longest side median 1155 px, minimum 1023–1026) | 30 / 30, same |
| Originals changed; files written but not PASS; unnamed controls | 0; 0; 0 | 0; 0; 0 |
| Time, 200 files (app's own count) | 22.4 s | 26.4 s |

The 12-image large set (`-Large`: 34–50 MP, half with EXIF orientation 3, 6 or 8) produced 12 of 12 correct and upright in 4.4 s. Photos reached the 0.98 quality ceiling under 300 KB. The noise images fit at a median quality of about 0.62 after reduction.

**Limits of this run.**
- Self-authored synthetic fixture, one machine.
- The minimum-size rule was 0, so noise could be reduced without limit. With a minimum longest side, those files become FAIL with the measured size instead.
- Truncated PNG, TIFF and GIF sources are not tested.
- The source check rejects a JPEG that its parser does not support (for example arithmetic or lossless coding). Windows imaging cannot decode those either, but a real camera file with stray bytes between segments would also be refused. That is untested on real files.

## Competitor comparison, recorded on an earlier build (2026-12-16)

Recorded on the comparison branch's own build, **not this pipeline**, and not repeated here. Caesium, NConvert and XnConvert are not installed on this machine. Same fixture and seeds, same contract (1600×1600 / 300 KB), checked by the same GDI+ verifier (`tests/benchmark/verify-folder.ps1` for files written by the other tools). `run-nconvert.ps1` is the NConvert harness used.

| Per 200-file set (seed 7 / 11) unless noted | Earlier build | Caesium CLT 1.5.0 | NConvert 7.315 loop (q95→25 until ≤ 300 KB) | NConvert preset q85 | XnConvert 1.118 window (seed 7 only) |
|---|---|---|---|---|---|
| Files delivered that break the contract or are damaged | 0 / 0 | 65 / 64 | 15 / 15 | 45 / 45 | 45 |
| Truncated JPEGs delivered as if fine | 0 | 15 / 15 | 15 / 15 (prints "Corrupt JPEG data", exits with success) | 15 / 15 | 15, no warning shown |
| EXIF-rotated photos delivered sideways | 0 | 30 / 29 (tag stripped, pixels not rotated) | 0 | 0 | 0 |
| PNGs named `.jpg` written as PNG bytes | 0 | 20 / 20 | 0 | 0 | 0 |
| Noise images under 300 KB | 4 / 30 | **30 / 30** | 4 / 30 | 0 / 30 | 0 / 30 (no size-target option) |
| Time, 200 files | 12.4–15.8 s through the UI | 39–45 s | 43–46 s | **10.6–11.5 s** | 16 s |

Other recorded results:
- **Large photos.** Caesium delivered 6 of 12 large photos correctly; the rotated ones were sideways.
- **Transparency** (10 PNGs named `.jpg`, 5 transparent). NConvert turned every transparent background black. This set was hand-made; no script for it is kept. The test above covers the same case for this pipeline.
- **Where incumbents were better.** NConvert matched every deliverable image, and its preset was about 25% faster. Caesium fits more quality into each byte: all 30 noise images at full size, against 4 of 30 for the earlier build.

**How this build compares.** Matching the recorded numbers against this build's run above is a hypothesis, not a measurement. This pipeline delivers the 30 noise images by shrinking their content and recording it, where the earlier build failed them. Whether a shrunk image is acceptable is the user's decision, through the contract's minimum longest side. Setup time with each tool was never measured with users.

## Pending

- Repeat the Caesium, NConvert and XnConvert runs on this pipeline with Fit and Pad contracts. The recorded runs used an earlier build. Neither tool's "exact size" behaviour has been verified, so no superiority claim is made.
- Source integrity checks for PNG, TIFF and GIF, and real camera JPEGs with unusual segment layouts.
- PNG and WebP output; keeping an sRGB ICC profile as a contract option.
- A user-selectable quality floor in the UI (the contract file supports it; the app accepts 0.45 only).
- CMYK and 16-bit sources.
- Real catalog images from users.
- Accessibility pass with Narrator.
- AOT publish of the app; installer and signing.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/18-batch-converter.md). This is a bounded working slice, not the full V2 specification. Windows builds, launch, AOT, accessibility, real fixtures, localization, original assets, installer/signing and actual competitive/user evidence must be recorded before promotion. No account, entitlement or release, and no backend beyond anonymous usage statistics (on by default, off in Settings).
