# Photo Rescue

Status: prototype; no signed installer or release approval. One synthetic incumbent benchmark (Czkawka CLI, exact copies only) is recorded below. No real-user evidence yet.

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

Still pending: byte verification, grouping by metadata or derivative (edited or re-saved copies are currently reported as missing), quarantine and restore.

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
- Neither tool recognizes the 10 re-saved edits as copies. Both call them distinct or missing, so derivative grouping remains the open gap. Czkawka's perceptual "similar images" mode was not run in this benchmark.
- The timings are not comparable as measured. The Czkawka time includes process start-up; the Photo Rescue time is the engine alone.
- Czkawka's default 8 KB minimum file size skips small files unless `-m` is lowered. The fixture's photos are about 40 KB, so this setting did not affect the result.

**App drive (UI Automation, same fixture).** The status read "50 of 120 incoming files have no exact copy in the archive. 300 archive files in 40 folders (72 same-size files hashed)." Lines 1–50 of the results are the missing files; matches show archive paths such as `2022\2022-04\Photo 4.jpg`. Pointed at an empty archive folder, the app warned that no photos were found instead of only reporting 120 missing. The drive found the "Compare imports" button had no accessible name; it is now named, and the rerun found 0 unnamed buttons or text boxes.

**Negative result recorded.** The previous top-level-only engine failed on a realistically nested archive: it reported 70 photos that were already archived as missing. That made it worse than the incumbent.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/08-duplicate-finder.md). This is a bounded working slice, not the full V2 specification. Before promotion, record Windows builds, launch, AOT, accessibility, real fixtures, localization, original assets, installer/signing, a perceptual or derivative comparison, and real user evidence. No account, backend, default telemetry, entitlement or release.
