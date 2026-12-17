# Photo Rescue

Status: prototype. Not signed, not released, not compared against an incumbent.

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

Picture comparison uses a 64-bit difference hash (dHash) of a 9×8 grey thumbnail decoded by the Windows imaging codecs, with EXIF orientation applied. It matches only when the aspect ratio is the same and at most 10 of 64 bits differ. Capture time (DateTimeOriginal), sub-second time and camera make/model come from EXIF. Formats with no installed codec (often RAW) are still compared by bytes and file-name partner.

## Safety and privacy
- Read-only review. Copy is the only write: new files in the chosen destination plus a manifest. Nothing is deleted, moved or overwritten, and the import is never changed.
- No upload, account or telemetry.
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
- Core tests 13/13: exact needs hash and byte equality; edit / burst / possible edit / different camera; aspect and signature; RAW partner; unreadable; copy with no overwrite, idempotent repeat copy and manifest; nested-folder refusal; cloud-only skip.
- `foundry check duplicate-finder`: 0 warnings; WindowsTests 2/2.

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
- KeepOne/Czkawka have not been run on the same fixture, so there is no superiority claim and no review-time comparison.
- Quarantine/restore of user-approved duplicates is not built. It is deliberately not needed for the import workflow (nothing is removed), and remains a brief item.
- Large libraries: no persistent index, so every review re-reads both folders. Speed beyond 360 files is unmeasured.
- Not done: AOT publish, installer, signing, localisation, high-contrast review.

See [V2 product brief](../../docs/products/briefs/08-duplicate-finder.md).
