# Document Finder

Status: prototype; no signed installer or release approval. One synthetic incumbent benchmark (Everything 1.4.1.1032) is recorded below; exact-ID recall on fresh held-out seeds is 98.9% (v4). It has not been compared with OCR-capable incumbents (Kensaku, Dowse) and has no real-user evidence.

## Implemented slice
Finds an ID or phrase in **scanned PDFs, images and text files** under a selected folder and its subfolders. Each match shows the file, page and line.

**Reading documents**
- PDFs (with or without a text layer) and images (PNG/JPEG/TIFF/BMP) are rendered with Windows.Data.Pdf and read with Windows.Media.Ocr on this PC. Each page is read at two scales, and lines that the passes read differently are both kept.
- No third-party parser, no network and no upload.
- Text, Markdown, CSV and log files are read as strict UTF-8.

**Matching (`IdMatcher`), shown in three labelled tiers, best first**
1. **Exact:** the search text as typed, ignoring case.
2. **Same ID:** the same letters and digits, ignoring case, spaces and separators, so `inv20260081` finds `INV-2026-0081`.
3. **Possible OCR misread, check the page:** equal only after folding characters OCR confuses on scans: O/Q/Ø/`()` to 0, I/L to 1, S to 5, B to 8, Z to 2. This tier applies only to IDs of 6 or more characters.

Matches must start and end on a token boundary. IDs one character apart, such as `INV-2026-0082` for `INV-2026-0081`, are deliberately **not** matched, because a near-miss ID is usually a different document.

**Index (`DocumentIndex`)**
- One plain local file per folder under `%LOCALAPPDATA%\WindowsFoundry\DocumentFinder`, written atomically.
- Only new documents and documents whose size or modified time changed are read again. Removed documents leave the index.
- Documents that couldn't be read stay listed as "Not searchable" with the reason, and are retried on the next search.
- A cancelled search keeps the documents already read and claims no result.

## Safety and constraints
- Read-only: nothing in the searched folder is changed.
- Linked folders are never followed. Hidden, system and unreadable folders or files are listed as skipped.
- Bounded at 5,000 documents, 300 pages per PDF and 300 shown matches; reaching the match limit is stated.
- Without a Windows OCR language, PDFs and images are listed as not searchable instead of being silently missed.

## Comparative benchmark: Everything 1.4.1.1032 (2026-12-15)
**Fixture.** Synthetic and reproducible, built with `tests/LocalSearch.Tests/Fixtures/make-scan-fixture.ps1 -Root <new folder> -Seed <n>`.
- 40 **image-only** PDFs with 1–4 pages each: JPEG pages at 200 dpi, quality 70, ±0.8° skew, speckle noise, and four fonts at 10–12 pt.
- Each page carries one labelled ID (invoice, serial, purchase order or contract) and two near-miss distractor IDs one character apart.
- Queries are typed as printed, in lower case, or without separators.

**Hardware.** Intel Core i5-13420H, 32 GB RAM, SSD, Windows 11 Pro 26200.

| | Tuning set (seed 7, 100 lookups) | Held out, seed 11 (91 lookups) | Held out, seed 13 (104 lookups, new) |
|---|---|---|---|
| Everything 1.4.1.1032, `content:` scoped to the right file | **0 / 100**. Also 0 / 100 as typed and 0 / 100 folder-wide; 300 searches in 318 s, every one applied and read | not run: it reads no text from image-only pages | not run |
| Document Finder v1 (exact + same ID) | 83 / 100 | — | — |
| v2: + measured Ø and `()` zero folds | 93 / 100 | 84 / 91 (92.3%), scored once | — |
| **v3: + second OCR pass at 200 dpi, lines that differ are kept** | **96 / 100** | **86 / 91 (94.5%)**, second look | **98 / 104 (94.2%)**, scored once |
| Wrong document or page ranked first (all versions) | 0 | 0 | 0 |
| First search, v3 (two OCR passes per page) | 97.1 s for 100 pages | 105.7 s for 91 pages | 101.3 s for 104 pages |
| First search, v2 (one pass) | 62.7 s | 57.1 s (56.4 s in the app) | — |
| Later searches (index reused) | 3.1 ms median query | 0.2 s in the app | 3.4 ms median query |

The second pass follows a finding from Invoice Inbox: single-pass OCR misreads mostly differ between render scales. It is a general method, not tuned to this fixture. Pooled held-out recall is **184 / 195 (94.4%)**, still just under the brief's 95% target. The second pass costs about 60% more time on the first search.
**How Everything was run.** The search was sent through Everything's own `-search` command line and its status-bar result count was read.
- Positive control: a text file holding the ID is found (1 object). The wrong ID gives 0.
- All 40 scans are found by name, but a word printed on every page is found in none of them. Everything's `content:` search reads raw file bytes and has no OCR, so image-only pages are invisible to it.
- The drive script is `tests/LocalSearch.Tests/Fixtures/everything-baseline.ps1`.

**Negative results and limits**
- **11 of 195 held-out IDs are still missed (5.6%).** Remaining OCR failure modes seen: a split prefix (`IN V`), `(NV` for `INV`, `S` read for 8, and `j` read for `/`. These were not added to the misread tier, to avoid tuning to the fixture. Folding S to 8 would also merge many real IDs.
- The brief's target is ≥95% exact-ID recall@10. It was **not met** by v3 (94.4% pooled held out). v4 below meets it on fresh seeds.
- The first search is slow: about 1 s per page with two single-threaded OCR passes. The brief's "30% lower median retrieval time" has not been compared with an OCR-capable incumbent.
- "Line" means the OCR line on the page, not a printed line number. There is no page image or bounding-box highlight yet.
- The fixture is synthetic, rendered from clean fonts. Real scans (photocopies, stamps, handwriting) are untested.

**App drive (UI Automation, held-out fixture)**
- The cold search read 40 documents and 91 pages in 56.4 s and returned `Exact | Scan 001.pdf · page 1 · line 2 | Serial number: SN RHE6-HG82…`.
- A warm search for `CTR44549` took 0.2 s and returned `Possible OCR misread, check the page | Scan 002.pdf · page 4 · line 29 | Contract: CTR/44/S49…`.
- The near-miss `CTR/44/540` returned "No matches."
- 0 unnamed buttons or text boxes. The "Find evidence" button now has an explicit accessible name.

## v4: damaged-ID rules and page consensus (2026-12-16)
All 11 v3 held-out misses were inspected. That means seeds 11 and 13 now count as **tuning data**, and v4 was scored on two **new seeds, 17 and 19**, generated after the rules were frozen. Each miss was an ID that no single OCR reading spelled correctly. Three general rules were added; each keeps a precision guard.

| Rule | Measured example | Guard |
|---|---|---|
| The **letter** S may stand for 5 or 8 | `INV-2026-S555` for INV-2026-8555; `SN SHXY-594F` | A printed digit 5 never matches 8 (`INV-2026-5555` is not INV-2026-8555), so real IDs are not merged. |
| A separator read as a stroke | `CTR140/802`, `CTR/40,t802`, `CTRf26/416`; `[NV` for `INV` | A 1 after a real separator stays a digit: `CTR/40/1802` never matches CTR/40/802. |
| **Page consensus** (new lowest tier, "Pieced together from damaged readings, check the page") | Page with `INV-6026-8741` and `INV-2026-8745`, searched for INV-2026-8741 | At least two readings on the same page, each one character off **at different places**, and IDs of 8+ characters. A different document's ID differs at the same place in every reading, so it is never pieced together. |

| Exact-ID recall@10 | v3 (previous) | **v4** |
|---|---|---|
| Fresh seed 17 (91 lookups) | 88 | **90** |
| Fresh seed 19 (99 lookups) | 97 | **98** |
| **Fresh pooled** | 185 / 190 (97.4%) | **188 / 190 (98.9%)** |
| Tuning seeds 7 / 11 / 13 | 96 / 86 / 98 | 100 / 91 / 103 |
| Wrong document or page ranked first | 0 | 0 |
| Near-miss queries (one non-confusable character changed) with any fuzzy hit, fresh seeds | 0 | 0 |
| Median query time (index reused) | 2.6–2.9 ms | 5.7–6.9 ms |

- **Target met.** The brief's ≥95% target is met on the fresh seeds, with 0 wrong first results.
- **Honest comparison.** The previous engine also did better on these seeds (97.4%) than on seeds 11 and 13 (94.4%). Part of the old shortfall was seed variance; v4's measured gain is 3 IDs out of 190.
- **Still missed.**
  - `PO-469000`, read as `po-469eee` / `PO-469005` (the zeros read as `e`, and the readings agree on the wrong character);
  - `CTR/20/642` and `SN DH46-ZEYD` on the fresh seeds.
- **Near-miss checks.** The near-miss check found fuzzy hits only for IDs that the fixture really prints as decoys.
- **Still not done.** No OCR-capable incumbent (Kensaku, Dowse) has been compared, and real scans are untested.

**App drive (UI Automation).**
- Fresh seed 17: the cold index of 91 pages took 162 s; the first two lookups found the right page in 0.2 s each; the near-miss `INV-2026-5502` returned "No matches".
- Seed 11: `INV-2026-8741` returned `Pieced together from damaged readings, check the page | Scan 033.pdf · page 2 · line 19 | Ref IN V-6026-8741…`; the near-miss `CTR/44/540` still returned "No matches".
- 0 unnamed buttons or text boxes.

`foundry check local-search`: 0 warnings, 35/35 Core and 2/2 Windows tests. The 11 new tests use the measured readings above, including the near-miss and longer-ID guards.
## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/06-local-search.md). Still needed before promotion:
- page images with highlights and an original-file link;
- duplicate and version grouping, and citation export;
- comparison with Kensaku and Dowse;
- a 500-scan corpus;
- AOT, installer/signing, localization and real-user evidence.

No account, backend, default telemetry, entitlement or release.
