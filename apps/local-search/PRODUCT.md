# Document Finder

Status: prototype. No signed installer, release approval, incumbent benchmark or user study.

## Implemented slice (2026-12-15): page evidence for identifiers in scanned documents
- **Scope:**
  - One folder the user enters, optionally with its subfolders. Linked, hidden and system folders are listed as not searched.
  - Documents: PDF, multi-page TIFF, PNG and JPEG. No text layer is needed.
  - Cloud-only files (Offline, RecallOnOpen or RecallOnDataAccess attribute) are listed as "stored only in the cloud; not downloaded" and never opened.
  - Network folders and linked roots are refused.
- **Reading:** the file is read once with shared access and hashed (SHA-256). Each page is rendered at 250 dpi (PDF) or decoded (images; EXIF orientation respected) and read by the OCR built into Windows, keeping every word's box. Nothing leaves the PC.
- **Matching:** identifiers match regardless of case, spaces and punctuation (`INV-2025-990611` = `inv 2025 990611` = `INV2025990611`). A match must start and end at a word or punctuation boundary, so an ID is not found inside a longer one. There are two clearly labelled tiers:
  - **Exact.**
  - **OCR-tolerant**, ranked after exact. It covers look-alike characters (O/0, I/l/1, S/5, B/8, Z/2, G/6), and, for IDs of 6+ characters, one known OCR slip: K read as IC or I<, H as I-I, m as rn, w as vv, d as cl, or one missing or extra thin stroke (I, l, 1).
  - A different digit or letter that OCR does not confuse never matches.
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

**Checks:** `foundry check local-search` reports 0 warnings, Core 29/29, WindowsTests 3/3 (both benchmark seeds).

## Not done
- **Incumbent comparison:** Kensaku, Dowse and Everything on the same corpus. Installing them needs owner approval.
- **Real archive:** 500 real scanned PDFs and 100 labelled tasks, plus median retrieval-time comparison.
- **Search features:** duplicate and version grouping beyond hash ordering; fuzzy text search (non-ID phrases in OCR text).
- **Indexing:** background or incremental queue; OCR languages other than the user profile's.
- **Release work:** AOT for both architectures, installer and signing.
- **Other formats:** encrypted PDFs are reported, not read. PDFs with a text layer are still OCR'd from the rendered page.

## Evidence and release gate
See the [V2 product brief](../../docs/products/briefs/06-local-search.md). This is a bounded slice on synthetic data, not the full V2 specification. Superiority over Everything, Kensaku or Dowse is not claimed. No account, backend, telemetry, entitlement or release.
