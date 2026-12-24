# Photo Rescue

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. Compared with Czkawka CLI 12.0.2 only through that tool's recorded results on the same synthetic fixtures (see "Czkawka comparison"); no real-user evidence.

## Job
Families copying phones and cameras onto a PC end up with a folder of new imports and an archive organised by year. Generic duplicate finders ask "what can I delete?". This app answers a different question: **what in this import is not yet in my archive, and can I copy exactly that without losing a separate original?** It never deletes, moves or overwrites. The import folder is only ever read.

## Workflow
1. Choose the import folder and the archive folder. Subfolders are included. Separate folders are required; one may not be inside the other.
2. **Review import.** Every import file gets one labelled class, with the archive file it relates to and the reason:
   - **Already archived (identical)**: same size and SHA-256, then every byte compared.
   - **Already archived (edited copy)**: same picture, same camera and capture instant, re-saved or resized.
   - **Probably archived, copied to be safe**: same picture, but a burst shot cannot be ruled out. Either capture time is missing on one side (for example a messenger copy) or there is no sub-second time and the size is the same.
   - **Similar but a separate shot**: same-looking picture taken at a different moment (burst frame), or by a different camera.
   - **RAW/JPEG partner**: same file name, one RAW and one processed file. These are distinct originals.
   - **Not in archive**.
   - **Could not be read**: neither compared nor copied.
3. Everything except the two "Already archived" classes is preselected. The user can untick or tick any row.
4. **Copy selected and verify.** Each file is:
   - written to a temporary file;
   - read back and compared by SHA-256 with what was read from the source;
   - renamed into place, never over an existing file (a free name such as `IMG_0003 (2).jpg` is used).

   A file already at the destination with identical bytes is reported and not copied again. `import-manifest.csv` records each source, destination, SHA-256 and result.

Picture comparison uses a 64-bit difference hash (dHash) of a 9×8 grey thumbnail decoded by the Windows imaging codecs, with EXIF orientation applied. It matches only when the aspect ratio is the same and at most 10 of 64 bits differ. When the hash finds nothing, a finer check runs: a 32×32 grey view normalised for brightness and contrast (`VisualSignature`), compared block by block with each archive photo of the same aspect and with its centred 90%. It matches at a worst-block distance of 0.30 or less and recognises light crops that the hash misses. A match from either check only names the candidate original; whether the file is left out of the copy plan is still decided by capture metadata, as above, and the reason says when the finer check found it. Capture time (DateTimeOriginal), sub-second time and camera make/model come from EXIF. Formats with no installed codec (often RAW) are still compared by bytes and file-name partner.

## Safety and privacy
- Read-only review. Copy is the only write: new files in the chosen destination plus a manifest. Nothing is deleted, moved or overwritten, and the import is never changed.
- No upload of files or results, and no account. Only anonymous usage statistics are sent (on by default, off in Settings).
- Hidden, system and linked files and folders are listed as skipped. Cloud-only placeholders (OneDrive "files on demand") are listed as not compared and are **never downloaded**.
- Destination inside the import folder is refused. UNC (network) paths are refused. Folders are limited to 50,000 supported files each.
- Uncertainty always resolves towards copying: a distinct original is never left behind because it resembled something.
- The previous top-level hash-only comparison (`ImportAudit.Compare`) remains in Core unchanged.

## Evidence (2026-12-15, this PC)
**Benchmark.** Synthetic, `DuplicateFinder.WindowsTests`. Archive: 120 photos in year folders, encoded by the Windows JPEG encoder with EXIF capture time, sub-second and camera. Import: about 240 labelled items. Two seeds, both passed the gates on the first run:

| Truth (per seed, ≈30 each) | Seed 80008 | Seed 81818 |
| --- | --- | --- |
| Exact copy (renamed) | 30 exact | 30 exact |
| Edit (re-saved q0.7 / brightened / resized 60%, metadata kept) | 30 edited copy | 30 edited copy |
| Edit with metadata stripped | 30 probable (copied) | 30 probable (copied) |
| Burst frame 1 s later | 30 separate shot | 29 separate shot, 1 not in archive |
| Burst frame same second, other sub-second | 30 separate shot | 30 separate shot |
| New photo | 27 not in archive, 3 separate shot | 29 not in archive, 1 separate shot |
| RAW partner (opaque bytes) | 25 partner | 27 partner |
| Unrelated RAW | 30 not in archive | 30 not in archive |

Gates, both seeds:
- 100% of exact copies byte-verified (30/30), and no non-identical file was called exact.
- **0 distinct originals left out of the copy plan.**
- Edits left out: precision 30/30, recall 30/30 for edits that keep metadata.
- Every planned copy (175 and 177) verified by SHA-256 and full byte comparison.
- Import and existing archive hashes unchanged.
- Review time about 0.7 s for 120 + 240 files.

"Separate shot" for a few new photos reflects similar synthetic scenes. They are still copied, so the cost is a less specific label, not data loss.

**Other checks.**
- Core tests 13/13 (before the 2026-12-19 port; now 19/19, see below): exact needs hash and byte equality; edit / burst / possible edit / different camera; aspect and signature; RAW partner; unreadable; copy with no overwrite, idempotent repeat copy and manifest; nested-folder refusal; cloud-only skip.
- `foundry check duplicate-finder`: 0 warnings; WindowsTests 2/2 (now 5/5).

**UI Automation drive of the built app.**
- Accessibility: 0 unnamed controls.
- Review gating:
  - Copy is disabled before a review.
  - Nested folders are refused with a message.
  - The cloud-only archive file was listed as not compared.
- Review classes and default selection:
  - The exact copy was unselected.
  - The metadata-less re-save of an archived photo was classed "probably archived" and selected.
  - A new JPEG and an undecodable NEF were classed "not in archive" and selected.
- Copy:
  - A destination inside the import folder was refused.
  - After the user unticked one row, 2 files were copied and verified, with a correct manifest.
  - Copying again added no duplicate files: "2 photos were already there with identical bytes" and a second manifest.
  - The import folder and the existing archive files were unchanged (SHA-256); copies matched their sources.

**Negative result from the drive.** The first build created `(2)` duplicates when the same selection was copied twice. It was safe, since nothing was overwritten, but it cluttered the archive. Fixed by recognising identical files at the destination, and covered by a test.

## Known gaps
- Synthetic photos only: no real phone export, HEIC, Live Photo pairs, video or face-heavy near-identical shots have been measured. HEIC needs the Windows HEIF extension; without it, HEIC files are compared by bytes only.
- RAW decoding depends on installed codecs. On this PC a NEF reported 0x88982F50 (no codec).
- The labelled corpus is about 240 items per seed, not the brief's 500 pairs.
- Czkawka was not re-run for this version: its numbers below come from the 2026-12-15/16 branch run on the same fixture scripts. KeepOne has not been run at all. There is no review-time comparison and no superiority claim beyond the measured rows below.
- Without capture metadata, the 10-bit hash links most burst frames to the shot they resemble (28 of 30 held-out bursts, labelled "Probably archived, copied to be safe"). They are copied, so nothing is lost, but the label is wrong. The finer check alone linked 2 of 60 distinct photos on the same set. Using it to separate bursts from edits when metadata is missing is the next measured step, not done.
- The finer check adds a second decode per photo: review of the 280-photo fixture took about 1.4–2.1 s instead of 0.9–1.2 s on this PC (roughly 2 ms more per photo; noisy, 3 runs each). Memory is about 2 KB per decoded photo (about 100 MB at the 50,000-file limit). Not measured on a large real library.
- Quarantine/restore of user-approved duplicates is not built. It is deliberately not needed for the import workflow (nothing is removed), and remains a brief item.
- Large libraries: no persistent index, so every review re-reads both folders. Speed beyond 360 files is unmeasured.
- Not done: AOT publish, installer, signing, localisation, high-contrast review.

## Ported from the archive-tree branch (2026-12-19)
An unmerged branch (`products/photo-rescue-archive-tree`) built a separate recursive hash audit with a visual hint and benchmarked it against Czkawka CLI 12.0.2. Main's review engine (above) is kept unchanged in design. Only these were brought over:

- **Fixture scripts**, unchanged, in `tests/DuplicateFinder.WindowsTests/Fixtures/`:
  - `make-photo-fixture.ps1`: 300 archive photos in year/month folders; 120 imports (70 exact renamed copies, 40 new, 10 re-saved at quality 70).
  - `make-derivative-fixture.ps1 -Seed n`: 200 archive photos; 80 imports with no metadata (10 exact; 10 each re-saved at quality 60, resized to 50%, brightened, cropped by 10%; 15 burst frames; 15 new).
  Both write `truth.tsv`. Use them to run another tool on identical files.
- **Edited-copy regression tests** (`EditedCopyFixtureTests`): the derivative cases rebuilt in C# on the held-out seeds 11 and 13. They run on every `foundry check` against main's detection.
- **`VisualSignature`**, as a fallback inside `PhotoReview` only (not a second engine). The block-distance method and the 0.30 threshold (frozen on seed 7 by the branch before held-out scoring) are unchanged. Cells are stored as bytes, and the comparison stops early once a pair exceeds the threshold.
- Its unit tests, adapted: signature behaviour, plus 2 review tests showing that a crop found by the finer check is still decided by metadata.

**Measured on this PC (2026-12-19), the branch's PowerShell fixtures, main's reader and review.** The finer check was added only because it links edits that main missed and adds no wrong links:

| Derivative fixture | Main before the port | Main with the finer check |
| --- | --- | --- |
| Seed 7 (tuning) crops linked to the right original | 6/10 | 10/10 |
| Seeds 11 + 13 (held-out) edited copies linked to the right original | 93/100 (crops 13/20) | **100/100** |
| Edited copies linked to a wrong original | 0 | 0 |
| Distinct photos (bursts + new) left out of the copy plan | 0/60 | 0/60 |
| New photos linked to anything | 0/30 | 0/30 |
| Burst frames linked, labelled "probably archived" (still copied) | 28/30 | 28/30 |

Main's existing benchmark (seeds 80008 and 81818) passed unchanged: exact 30/30, edits 30/30 at 30/30 precision, and 0 originals left out. One burst on seed 81818 moved from "not in archive" to "separate shot". Both labels mean the file is copied.

**Czkawka comparison.** Czkawka numbers are the branch's recorded run of 2026-12-15/16, not re-measured. The branch's run used an Intel Core i5-13420H, 32 GB RAM, SSD and Windows 11 Pro 26200. Photo Rescue numbers are main's code on the same fixture scripts, run on 2026-12-19.

| Exact-copy fixture (`make-photo-fixture.ps1`) | Exact copies found (of 70) | New photos listed as missing (of 40) | Wrong matches | Missing list given directly? |
| --- | --- | --- | --- | --- |
| Czkawka 12.0.2 `dup -r Archive -d PhoneImport -d Archive -H` (branch run) | 70 | not reported | 0 | no: matched files only; the user subtracts them |
| Photo Rescue (main) | 70, byte-verified | 40 | 0 | yes: every import file is classified, and the 50 to copy are preselected |

The 10 re-saves were labelled "Probably archived, copied to be safe", linked to the right archive photo. Neither tool's timing is comparable. Czkawka took 0.19 s for the whole process; main took about 2–3.5 s for the whole review, including decoding every photo.

| Derivative fixture, held-out seeds 11 + 13 | Edited copies linked to the right original | Distinct photos linked |
| --- | --- | --- |
| Czkawka 12.0.2 `image -s 5 -z Triangle`, its best setting (branch run) | 77/100 (crops 0/20) | 3/60 |
| Czkawka `-s 10 -z Lanczos3` (branch run) | 80/100 | 5/60 |
| Photo Rescue (main with the finer check) | **100/100** | 28/60, all burst frames labelled "probably archived" and still copied; 0 of 30 new photos |

Photo Rescue's recall advantage on light crops holds on this synthetic set. **Its labelling precision without metadata is worse than Czkawka's.** The branch's "98% precision" came from its own stricter hint and does not describe main. No file is left out of the copy plan without byte identity or matching capture metadata.

**Bug found in main and fixed.** For a photo stored sideways with an EXIF rotation tag (common for portrait phone photos), the reader requested a 9×8 thumbnail. That thumbnail is rotated to 8×9 after scaling, but it was read as 9×8. As a result, such a photo never matched an upright export of itself (16–25 of 64 bits apart on 5 synthetic scenes). The reader now requests 8×9 for rotated frames, giving 0 bits apart. `PhotoTaggedAsRotatedMatchesItsUprightExport` covers it. Unrotated photos are unaffected. Before the fix, two tagged photos still matched each other.

**Left out, deliberately.**
- The branch's recursive `ImportAudit` changes and its "Looks like an edited copy (check)" state. Main's `PhotoAudit`/`PhotoReview` already walk subfolders, verify bytes and classify edits by metadata. A second engine would duplicate them.
- The branch's UI and status-line changes, which were built for that engine.
- `EditedCopyAuditTests`, which test the branch's `ImportAudit` API. The new review and fixture tests cover the same behaviour against main.
- The branch's UI Automation drive results. They describe the branch's app, not this one, and the drive was not repeated here.

**Checks for this port:**
- Core tests 19/19 (13 before; added 4 signature tests and 2 review tests).
- WindowsTests 5/5 (2 before; added 2 held-out fixture seeds and the rotation regression).
- With the finer check disabled, both fixture seeds fail. With the rotation fix reverted, the rotation test fails.

**Not verified here:** an AOT publish on ARM64, a UI drive of this build, real camera photos, HEIC, RAW, and faces.

See [V2 product brief](../../docs/products/briefs/08-duplicate-finder.md).
