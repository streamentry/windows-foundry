# Document Finder

Status: prototype; no signed installer or release approval. One synthetic incumbent benchmark (Everything 1.4.1.1032) is recorded below. It has not been compared with OCR-capable incumbents (Kensaku, Dowse) and has no real-user evidence.

## Implemented slice
Finds an ID or phrase in **scanned PDFs, images and text files** under a selected folder and its subfolders. Each match shows the file, page and line.

**Reading documents**
- PDFs (with or without a text layer) and images (PNG/JPEG/TIFF/BMP) are rendered with Windows.Data.Pdf and read with Windows.Media.Ocr on this PC.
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

| | Tuning set (seed 7, 100 lookups) | Held-out set (seed 11, 91 lookups, scored once) |
|---|---|---|
| Everything 1.4.1.1032, `content:` scoped to the right file | **0 / 100**. Also 0 / 100 as typed and 0 / 100 folder-wide; 300 searches in 318 s, every one applied and read | not run: it reads no text from image-only pages |
| Document Finder, first version (exact + same ID only) | 83 / 100 | — |
| Document Finder, after adding the measured Ø and `()` zero folds | **93 / 100** | **84 / 91 (92%)** |
| Wrong document or page ranked first | 0 | 0 |
| Found only through the "possible misread" tier | 13 | 5 |
| First search: OCR of every page | 62.7 s for 100 pages | 57.1 s for 91 pages (56.4 s in the app) |
| Later searches (index reused) | 2.5 ms median query | 0.2 s in the app |

**How Everything was run.** The search was sent through Everything's own `-search` command line and its status-bar result count was read.
- Positive control: a text file holding the ID is found (1 object). The wrong ID gives 0.
- All 40 scans are found by name, but a word printed on every page is found in none of them. Everything's `content:` search reads raw file bytes and has no OCR, so image-only pages are invisible to it.
- The drive script is `tests/LocalSearch.Tests/Fixtures/everything-baseline.ps1`.

**Negative results and limits**
- **7 held-out IDs are still missed (8%).** Remaining OCR failure modes seen: a split prefix (`IN V`), `(NV` for `INV`, `S` read for 8, and `j` read for `/`. These were not added to the misread tier, to avoid tuning to the fixture. Folding S to 8 would also merge many real IDs.
- The brief's target is ≥95% exact-ID recall@10. **That target is not met** (92% held out).
- The first search is slow: about 0.6 s per page, single-threaded. The brief's "30% lower median retrieval time" has not been compared with an OCR-capable incumbent.
- "Line" means the OCR line on the page, not a printed line number. There is no page image or bounding-box highlight yet.
- The fixture is synthetic, rendered from clean fonts. Real scans (photocopies, stamps, handwriting) are untested.

**App drive (UI Automation, held-out fixture)**
- The cold search read 40 documents and 91 pages in 56.4 s and returned `Exact | Scan 001.pdf · page 1 · line 2 | Serial number: SN RHE6-HG82…`.
- A warm search for `CTR44549` took 0.2 s and returned `Possible OCR misread, check the page | Scan 002.pdf · page 4 · line 29 | Contract: CTR/44/S49…`.
- The near-miss `CTR/44/540` returned "No matches."
- 0 unnamed buttons or text boxes. The "Find evidence" button now has an explicit accessible name.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/06-local-search.md). Still needed before promotion:
- page images with highlights and an original-file link;
- duplicate and version grouping, and citation export;
- comparison with Kensaku and Dowse;
- a 500-scan corpus;
- AOT, installer/signing, localization and real-user evidence.

No account, backend, default telemetry, entitlement or release.
