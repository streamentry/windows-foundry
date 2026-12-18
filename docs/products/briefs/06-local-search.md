# 6. Document Finder for Scanned Archives

State: prototype slice (2026-12-15). Scanned PDF/TIFF/image ID search uses Windows OCR word boxes: an exact tier and a labelled OCR-tolerant tier, a page highlight, a citation CSV with SHA-256, per-page coverage, cloud files skipped, and a hash-keyed OCR cache. Synthetic benchmark, 100 tasks: recall@10 is 99 on the development seed and 97 on the held-out seed (the first run was 94, below the gate); 0 hits on near-misses. Incumbent comparison and the real 500-PDF corpus are pending; see apps/local-search/PRODUCT.md. Reviewed 2026-12-12. Original product identity: local-search.

## Target customer
Office staff retrieving evidence from scanned contracts and manuals

## Verified baseline
Everything 1.5 supports content indexing; Kensaku offers local lexical/semantic search with OCR and highlights; Dowse also has local OCR and content previews.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://voidtools.com/forum/viewtopic.php?t=9793
- https://github.com/yjid/kensaku
- https://lter.space/dowse/en/

## Job and proposed advantage
Find a clause, serial number or invoice reference with a verifiable page image and clear index coverage.

## Complete minimum workflow
Selected folders only; search exact IDs with normalization, fuzzy OCR separately, page-level bounding-box highlight, original-file link, duplicate/version grouping, explicit stale/failed pages, export reference with page and file hash. Local OCR on demand and no cloud-placeholder hydration.

## Comparative benchmark and release gate
500 scanned PDFs + 100 labeled exact/fuzzy tasks; compare Kensaku/Dowse plus Everything where appropriate. >=95% exact-ID recall@10 and 100% correct page link on retrieved evidence; report failed pages; 30% lower median retrieval time. No claim of exhaustive corpus unless coverage complete.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: search scanned PDF contents Windows offline; find serial number in PDF.

Free scoped search and citation export; $29.99 recurring archive profiles, incremental OCR queues and saved queries.

## Stop condition
Hold if OCR/page evidence and index reliability fail or competitors already meet task.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
