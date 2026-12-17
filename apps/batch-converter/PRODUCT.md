# Marketplace Delivery Converter

Status: prototype. There is no signed installer, no release approval and no competitive benchmark yet.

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

## Pending

- Incumbent comparison (XnConvert and Caesium on the same fixtures, end-to-end time including a verification script). Neither is installed here, and downloading needs owner approval. Neither tool's "exact size" behaviour has been verified, so no superiority claim is made.
- PNG and WebP output; keeping an sRGB ICC profile as a contract option.
- A user-selectable quality floor in the UI (the contract file supports it; the app accepts 0.45 only).
- CMYK and 16-bit sources.
- Real catalog images from users.
- Accessibility pass with Narrator.
- AOT publish of the app; installer and signing.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/18-batch-converter.md). This is a bounded working slice, not the full V2 specification. Windows builds, launch, AOT, accessibility, real fixtures, localization, original assets, installer/signing and actual competitive/user evidence must be recorded before promotion. No account, backend, default telemetry, entitlement or release.
