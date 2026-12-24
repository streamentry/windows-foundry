# Scanned Document Finder

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. No incumbent benchmark or user study.

## Implemented slice (2026-12-15): page evidence for identifiers in scanned documents
- **Scope:**
  - One folder the user enters, optionally with its subfolders. Linked, hidden and system folders are listed as not searched.
  - Documents: PDF, multi-page TIFF, PNG and JPEG. No text layer is needed.
  - Cloud-only files (Offline, RecallOnOpen or RecallOnDataAccess attribute) are listed as "stored only in the cloud; not downloaded" and never opened.
  - Network folders and linked roots are refused.
- **Reading:** the file is read once with shared access and hashed (SHA-256). Each page is rendered at 250 dpi (PDF) or decoded (images; EXIF orientation respected) and read by the OCR built into Windows, keeping every word's box. Files, pages and recognized text never leave the PC.
- **Matching:** identifiers match regardless of case, spaces and punctuation (`INV-2025-990611` = `inv 2025 990611` = `INV2025990611`). A match must start and end at a word or punctuation boundary, so an ID is not found inside a longer one. There are two clearly labelled tiers:
  - **Exact.**
  - **OCR-tolerant**, ranked after exact. It covers look-alike characters (O/Ø/0, I/l/1, S/5, B/8, Z/2, G/6, and the letter S for 8), a zero read as `()` inside an ID, and, for IDs of 6+ characters, one known OCR slip: K read as IC or I<, H as I-I, m as rn, w as vv, d as cl, or one missing or extra thin stroke (I, l, 1). Where the typed ID has a separator, a thin stroke read in its place (t, f, j, l, i, or a 1 joined to the previous character: `CTRj94/115`, `CTR/40,t802`, `CTR140/802`) is also accepted.
  - A different digit or letter that OCR does not confuse never matches. A printed digit 5 never matches 8 and a printed 8 never matches 5; only the letter S may stand for either.
  - Known trade-off: an ID that differs only by a missing I/l/1 is shown as OCR-tolerant, because it looks exactly like an OCR dropout. The user decides from the page image.
- **Evidence:** each match shows the page image with the matched words highlighted, the file hash prefix, and an Open document button. "Export citations" writes a new CSV (never overwrites; formulas neutralised) with query, tier, file, page, SHA-256, the box relative to the page, what OCR read, and every coverage gap.
- **Coverage:** every document gets per-page states: read, no recognisable text, or failed with a reason. Unreadable documents also get a reason; Windows errors without a message fall back to their error code. The summary says "Every page was searched." only when that is true; otherwise "Results cover only the pages read."
- **Saved page text:** OCR results are stored under `%LOCALAPPDATA%\WindowsFoundry\LocalSearch\ocr-cache`, keyed by the file's SHA-256 and the OCR language. A changed file is never answered from old text. Documents with failed pages are not saved, so they are retried. "Clear saved page text" removes everything.
- **Text files:** the existing exact line search for TXT/MD/CSV/LOG is still included, top folder only.

## Evidence (this PC, Windows 11 10.0.26200, Windows OCR en-US)
**Synthetic scanned-archive benchmark (brief 06 shape, synthetic data):**
- **Corpus:** 40 image-only documents (35 PDF, 5 multi-page TIFF), 98–100 pages at 200 dpi, with 0.8° skew, speckle and JPEG compression. 100 planted identifiers, each printed once, plus 50 near-miss identifiers (one non-confusable digit changed) elsewhere. Each query is typed in a different form from the print.
- **Development seed 60006:** the first run gave recall@10 **94/100**, below the 95% gate; this negative result is recorded. The misses were letters split by OCR (K→IC, K→I<, H→I-I) and a dropped leading I (INV→NV, three times). After adding the OCR-slip rules: **99/100** (exact tier 94).
- **Held-out seed 61234** (generated after the rules were fixed): **97/100** (exact tier 93).
- **Correctness on both seeds:** 0 hits on near-misses, 0 hits in the wrong place on the right page, 0 other wrong hits. Every retrieved hit's page and box overlap where the identifier was printed.
- **Held-out misses, not tuned for:**
  - `INV-2024-466240` read as `TW-2024-466240`
  - `WV11-1085-M` read as `m/`
  - `INV-2025-857984` read as `TN V —2025—857984`
  - one development-seed line OCR did not return at all
- **Speed:** OCR about 1.2 s per page. 100 queries over saved page text: 0.2–0.35 s in total.

**Tests:**
- Blank page → "no recognisable text".
- Broken PDF → skipped with a reason.
- Cache: same content is served from saved text; changed content is read again, and the old ID is no longer found.
- Rendered page size equals the size the boxes refer to.
- Core tests cover ID matching, slips, near-miss exclusion, ranking, coverage text, the CSV and the cache.

**UI Automation drive of the built app:**
- 0 unnamed interactive controls.
- Search `khm4827731` over an image-only PDF archive:
  - 1 exact hit: `agreement.pdf` page 2, read as "KHM 482-7731".
  - The near-miss `KHM 482-7737` in another PDF was not matched.
  - The cloud-only copy was listed and not read; the broken PDF was listed with its reason.
- The second search used saved page text (2.5 s versus 6 s).
- The citation CSV contained the SHA-256, page, box and gaps. A second export to the same file was refused.
- A two-character query explains that scanned documents need 3+ letters or digits.
- "Clear saved page text" removed 2 entries.
- **Not verified:** the on-screen highlight. The PC was locked during the drive, so no screenshot was possible. The box values were checked numerically.

**Checks (2026-12-15):** `foundry check local-search` reported 0 warnings, Core 29/29, WindowsTests 3/3 (both benchmark seeds).

## Ported from the unmerged scanned-PDF branch (2026-12-19)
The `products/document-finder-scans` branch built a second index and matcher for the same job. Main keeps its own design (page boxes, coverage, citations, OCR cache). Only these parts were brought over:
- **Everything comparison, recorded result (branch's run, 2026-12-15, not re-run here).** Everything 1.4.1.1032 found **0 / 100** IDs on the branch's tuning seed 7 with `content:` scoped to the right file. It was also 0 / 100 as typed and 0 / 100 folder-wide; all 300 searches were applied and read.
  - Positive control: a text file holding the ID was found, and a wrong ID gave 0.
  - Everything's `content:` reads raw file bytes and has no OCR, so image-only pages are invisible to it. It found all 40 scans by name, but a title word printed on every page in none of them.
  - Branch hardware: Intel Core i5-13420H, 32 GB RAM, SSD, Windows 11 Pro 26200.
  - Scripts: `tests/LocalSearch.Tests/Fixtures/make-scan-fixture.ps1 -Root <new folder> -Seed <n>` builds that fixture: 40 image-only PDFs, one labelled ID per page plus two near-miss decoys one digit apart on the same page, queries as printed, lower case or without separators. `everything-baseline.ps1 -Fixture <folder>` drives an already installed Everything; it installs nothing. The personal path in the branch's probe list was replaced with the Documents folder.
- **Measured OCR readings as regression tests** (`MeasuredReadingsTests`, 28 cases). The branch recorded these Windows OCR readings; they are replayed against main's matcher, with near-miss guards. Four main lacked were added to the OCR-tolerant tier:
  - Ø for 0;
  - `()` for 0;
  - the letter S for 8;
  - a separator read as t/f/j/l/i or a joined 1.
  The last two are the branch's v4 rules; the first two came from its v2. U read as IJ, and zeros read as `e`, are recorded as unmatched gaps, not tuned for.
- **Measured with main's own reader** (this PC, Windows 11 build 26300, Windows OCR en-US, 2026-12-19):

| Recall@10, branch fixture | Main before | Main after port |
|---|---|---|
| Seed 7 (branch tuning seed) | 85 / 100 | 97 / 100 |
| Seeds 17 + 19 (the branch's v4 held-out seeds; the ported rules predate them) | 174 / 190 (91.6%) | 186 / 190 (97.9%) |
| Seeds 23 + 29 (generated here after the rules were frozen) | 173 / 193 (89.6%) | **184 / 193 (95.3%)** |
| Wrong document or page ranked first, all seeds | 0 | 0 |

  On main's own benchmark, before and after are the same: seed 60006 gives 99 / 100 and seed 61234 gives 98 / 100. Two fresh seeds, 62001 and 62002, give 96 and 98 after. Across all four seeds there were 0 hits on printed near-misses, 0 wrong-place hits, and 0 hits for 393 unprinted near-miss queries.
  - The earlier 97 / 100 on seed 61234 is now read as 98 / 100 on this PC, unchanged code: Windows OCR output varies between runs and builds.
  - Branch's own figures for comparison, its run on 2026-12-16: v4 188 / 190 on seeds 17 + 19 with two OCR passes per page.
- **Not ported: page consensus** (the branch's v4 combination of one-character-off readings). It needs several readings of the same print. Main reads each page once, so a second OCR pass (200 dpi, or 0.8× for images, boxes mapped into the first pass) was prototyped in a test harness on main's benchmark. With consensus, readings of one print had to overlap and be wrong at different places.

| Main benchmark, recall@10 | One reading (shipped) | + second reading | + second reading + consensus |
|---|---|---|---|
| Seeds 60006 / 61234 / 62001 / 62002 | 99 / 98 / 96 / 98 (391 / 400) | 100 / 98 / 99 / 98 (395 / 400) | 395 / 400; **0 IDs found only by consensus** |
| Wrong or near-miss hits | 0 | 0 | 0 |

  - Consensus added nothing, so it is left out.
  - The second reading found 4 more IDs out of 400 but cost about 70% more OCR time on the first search (about 62 s more per 100 pages). It is not adopted here: that trade-off is a product decision for a separate change.
- **Also not ported:**
  - The branch's `DocumentIndex` line index and `ScanReader`: a second search engine, which main already covers with page boxes and the OCR cache.
  - Its three-tier `IdMatcher` ("same ID" as its own tier). Main treats separator and case differences as exact.
  - Its guard that a 1 after a real separator is a digit. Main keeps its documented trade-off of showing such IDs as OCR-tolerant.
  - Its UI changes.

**Checks (2026-12-19):** `foundry validate` passed (19 apps). `foundry check local-search` reported 0 warnings, Core 57/57 (was 29), WindowsTests 3/3; the benchmark gave seed 60006 99/100 and seed 61234 98/100, with 0 near-miss hits. x64 Native AOT publish reported 0 warnings and its launch check passed. ARM64 was not built.

## Not done
- **Incumbent comparison:** Kensaku and Dowse on the same corpus; Everything re-run on main's own benchmark corpus. Installing them needs owner approval. The only recorded incumbent result is the branch's Everything run above.
- **Largest remaining OCR gap seen:** U read as IJ or 1J (4 of the 13 misses after the port on seeds 17, 19, 23 and 29). Lines OCR did not return at all cannot be found by any matcher.
- **Real archive:** 500 real scanned PDFs and 100 labelled tasks, plus median retrieval-time comparison.
- **Search features:** duplicate and version grouping beyond hash ordering; fuzzy text search (non-ID phrases in OCR text).
- **Indexing:** background or incremental queue; OCR languages other than the user profile's.
- **Release work:** AOT for both architectures, installer and signing.
- **Other formats:** encrypted PDFs are reported, not read. PDFs with a text layer are still OCR'd from the rendered page.

## Evidence and release gate
See the [V2 product brief](../../docs/products/briefs/06-local-search.md). This is a bounded slice on synthetic data, not the full V2 specification. Superiority over Everything, Kensaku or Dowse is not claimed. No account, entitlement or release, and no backend beyond anonymous usage statistics (on by default, off in Settings).
