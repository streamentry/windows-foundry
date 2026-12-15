# Photo Rescue

Status: prototype; no signed installer or release approval. Two synthetic incumbent benchmarks against Czkawka CLI 12.0.2 are recorded below: exact copies, and edited copies against its similar-images mode. No real-user evidence yet.

## Implemented slice
Read-only comparison of two distinct, non-overlapping local folders, including their subfolders (for example `Archive\2023\2023-07` or `PhoneImport\DCIM\100APPLE`). Supported JPEG/PNG/HEIC/RAW/photo/video files are hashed with SHA-256. Each file's size and modified time are checked before and after reading. Only archive files with the same size as an incoming file are hashed. Results list the incoming files that have no exact copy in the scanned archive first, then the files that do, each with the path of its archive copy. The app never deletes, renames, moves or uploads files, and it doesn't guess visual similarity.

## Safety and constraints
- Paths are entered explicitly.
- File counts are bounded: 2,000 incoming and 50,000 archive files.
- The scan can be cancelled.
- Linked folders are never followed.
- Hidden, system, linked and unreadable subfolders are not entered. Each one is listed in the result, so a "missing" verdict never silently covers a folder that wasn't read.
- If the archive folder holds no supported files, the status says so instead of reporting every photo as missing.
- "Missing" means no match in the scanned scope. It is not proof that the photo is absent everywhere.
- A hash match is a strong candidate, not a byte-for-byte confirmation.
- There are no destructive actions.

Edited copies (re-saved, resized, brightened, lightly cropped) of an archive photo are flagged "Looks like an edited copy (check)", naming the archive photo and the visual difference. This is a hint to open both, never a reason to delete. Still pending: byte verification, metadata grouping, quarantine and restore, and a real-photo corpus.

## Comparative benchmark: Czkawka CLI 12.0.2, exact copies (2026-12-15)
**Fixture.** Synthetic and reproducible, built with `tests/DuplicateFinder.Tests/Fixtures/make-photo-fixture.ps1 -Root <new folder>`.
- The archive holds 300 JPEGs sorted into `year\year-month` folders.
- The phone import holds 120 JPEGs:
  - 70 byte-identical copies of archive photos, renamed with camera names (`IMG_0001.jpg` and so on);
  - 40 new photos;
  - 10 photos re-saved at JPEG quality 70.
- The labels are written to `truth.tsv`.

**Task.** List the incoming photos that are not yet in the archive.

**Hardware.** Intel Core i5-13420H, 32 GB RAM, SSD, Windows 11 Pro 26200.

| Tool and configuration | Exact copies found (of 70) | New photos reported missing (of 40) | Wrong matches | Missing list given directly? | Time |
|---|---|---|---|---|---|
| Photo Rescue before this change (top-level archive only) | **0** | 40 | 0 | yes, but **wrong**: all 120 were reported missing | 39 ms engine |
| Czkawka CLI 12.0.2 `dup -r Archive -d PhoneImport -d Archive -H` | 70 | not reported | 0 | **no**: it lists matched files only, and the user has to subtract them from the import | 0.19 s process |
| Photo Rescue after this change (recursive, size prefilter) | 70 | 40 | 0 | yes, listed first, with archive paths for matches | 56–59 ms engine, 3 runs; 72 of 300 archive files hashed |

**What is and isn't shown**
- Czkawka is just as accurate on exact copies.
- Photo Rescue answers this task directly. Czkawka needs a manual subtraction step.
- Neither tool recognizes the 10 re-saved edits as copies. Both call them distinct or missing, so derivative grouping remains the open gap. Czkawka's perceptual "similar images" mode was not run in this benchmark; see the next section.
- The timings are not comparable as measured. The Czkawka time includes process start-up; the Photo Rescue time is the engine alone.
- Czkawka's default 8 KB minimum file size skips small files unless `-m` is lowered. The fixture's photos are about 40 KB, so this setting did not affect the result.

**App drive (UI Automation, same fixture).** The status read "50 of 120 incoming files have no exact copy in the archive. 300 archive files in 40 folders (72 same-size files hashed)." Lines 1–50 of the results are the missing files; matches show archive paths such as `2022\2022-04\Photo 4.jpg`. Pointed at an empty archive folder, the app warned that no photos were found instead of only reporting 120 missing. The drive found the "Compare imports" button had no accessible name; it is now named, and the rerun found 0 unnamed buttons or text boxes.

**Negative result recorded.** The previous top-level-only engine failed on a realistically nested archive: it reported 70 photos that were already archived as missing. That made it worse than the incumbent.

## Edited copies vs Czkawka similar images (2026-12-16)
**Method.** Photos with no exact copy are decoded by the built-in Windows imaging codecs into a 32×32 grayscale view, normalized for brightness and contrast. The score is the worst 4×4 block difference, also checked against the archive photo's centred 90% to catch light crops. The decoding is read-only and offline.

**Fixture.** `tests/DuplicateFinder.Tests/Fixtures/make-derivative-fixture.ps1` builds a synthetic, labelled set of 200 archive photos and 80 imports:
- 10 exact copies;
- 10 re-saved at quality 60, 10 resized to 50%, 10 brightened and 10 cropped by 10% (each with a known original);
- 15 burst shots of the same scene with the subject moved (distinct photos that must not be called copies);
- 15 unrelated new photos.

**Threshold.** Set to 0.30 on seed 7 and frozen before scoring seeds 11 and 13. On seed 7, copies scored at most 0.194 and the nearest different photo 0.485.

| Held-out (seeds 11 + 13) | Copies linked to the right original | Distinct photos wrongly linked | Copies linked to a wrong original |
|---|---|---|---|
| **Photo Rescue** (T = 0.30) | **100 / 100** | 2 / 60 (both burst shots) | 0 |
| Czkawka 12.0.2 `image -s 5 -z Triangle` (its best result) | 77 / 100 (0 / 20 crops) | 3 / 60 | 0 |
| Czkawka `-s 10 -z Lanczos3` | 80 / 100 | 5 / 60 | 0 |
| Czkawka default (`-s 5`, Nearest filter) | 10 / 50 on seed 7 (exact only) | 0 / 30 | 0 |

- **Precision.** For proposed edited copies, precision is 100 / 102 = **98.0%**, meeting the brief's ≥95% target on this synthetic set. It is not proven on real photos.
- **False links.** Both came from burst shots, which is why the label says "check" and nothing is ever offered for deletion.
- **Speed.** About 2.6 ms per photo to decode and sign; 0.8–0.9 s for a whole 280-photo set.
- **Negative results.**
  - Czkawka's default settings found none of the 40 edited copies on seed 7.
  - Neither tool was run on real camera photos, RAW, HEIC or rotated (EXIF) images.
  - Faces and near-identical people were not tested.
  - The brief's 500-pair corpus and review-time comparison with KeepOne are still not done.

**App drive (UI Automation), held-out seed 11.**
- Status line: "29 of 80 incoming files have no copy in the archive. 41 look like edited copies… open both before deciding."
- The app output, scored against the answer key:
  - exact 10/10;
  - edited copies 40/40, each matched to the right original;
  - burst shots flagged as "check" 1/15;
  - new photos all left missing.
- An empty archive still gives the path warning.
- 0 unnamed buttons or text boxes.

`foundry check duplicate-finder`: 0 warnings, 13/13 tests (6 new: signature behaviour, audit with a stand-in decoder, no decoder means no guess, undecodable photos counted).
## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/08-duplicate-finder.md). This is a bounded working slice, not the full V2 specification. Before promotion, record Windows builds, launch, AOT, accessibility, real fixtures, localization, original assets, installer/signing, a perceptual or derivative comparison, and real user evidence. No account, backend, default telemetry, entitlement or release.
