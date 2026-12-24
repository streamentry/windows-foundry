# 21. Table Cleaner (intake OFL-08)

State: prototype scaffold created 2026-12-24 from `templates/foundry-window-app` (see [apps/table-cleaner](../../../apps/table-cleaner/PRODUCT.md)). No product job is implemented, no incumbent has been installed or timed, and no benchmark has run. Owner decision, 2026-12-24: scaffold now as an unvalidated prototype, before demand evidence. That decision authorizes the scaffold only. The benchmark gate below must pass before any build beyond the starter.

Intake: [ideas/registry.json](../../../ideas/registry.json) OFL-08, "DuckDB-Powered Giant CSV & Parquet Cleaner", rank 18 in [ideas/top-250.md](../../../ideas/top-250.md). "Table Cleaner" is a working product name; the owner decides the name.

## Target customer
Operations and data analysts who clean large confidential CSV or Parquet tables before reporting and who cannot send those tables to a cloud converter. This is the registry's buyer. It is a hypothesis with no interviews behind it.

## Demand and sources
- Demand: unknown. The intake supplied no sources, and the registry excludes unsourced market claims from rankings and forecasts.
- Required before a build beyond the scaffold: search, repeat-use or spending evidence from two independent signals, and five real target-user observations (discovery, not proof). None is recorded yet.
- Sources: none recorded.

## Verified baseline
None yet. On this PC on 2026-12-24 (read-only check): 31.6 GB RAM, 12 logical CPUs, Excel not registered, LibreOffice not found, DuckDB CLI not found, and the Python `duckdb` module not installed. Nothing was installed, because installing DuckDB or LibreOffice is a download that needs owner permission.

## Job and proposed advantage (hypothesis)
Filter, deduplicate and join large CSV or Parquet files visually, then export a checked result. The proposed advantage is a previewed, checkable path: every removed or changed row and every type decision is shown before export, the source file is never changed, and an export comes with a check report. This is not measured. The registry risks apply: claims such as "opens 5 GB files instantly" require measurement, and incorrect joins or type inference can silently corrupt results.

## Standalone or mode decision (2026-12-24)
- Closest existing apps: `file-organizer` (Invoice Inbox) writes a reconciliation CSV for invoices, but its buyer (freelancers and small offices) and job (filing invoices) differ. `batch-converter` (Marketplace Delivery Converter) converts images for delivery, a different input and outcome. No existing app filters, deduplicates or joins tables.
- Several intake ideas in [ideas/top-250.csv](../../../ideas/top-250.csv) (for example WQ-010 to WQ-015 and the WIN-POWER and WIN-OFFICE families) name OFL-08 as their nearest match. They are not built. If this idea passes its gate, they become candidate modes of one app, not separate listings.
- Decision: standalone candidate for now. Review after the benchmark, or by 2027-01-31 if the benchmark has not run, whichever is first. If it has not run by then, re-rank the idea in the top-250 list.

## Competitive gate (status)
- [docs/products/COMPETITIVE_STRATEGY.md](../COMPETITIVE_STRATEGY.md) and `competitive-specs.json` were read on 2026-12-24. No competitive spec exists for this idea. The 20 stable IDs are unchanged, and OFL-08 is an intake idea rather than one of them. A spec is added only after the demand check passes.
- Incumbents to compare, not yet installed or verified: Microsoft Excel with Power Query, LibreOffice Calc, a DuckDB CLI or Python binding (a technology choice that the benchmark must justify), and scripts such as pandas or csvkit (the "prefer scripts" baseline). Versions, settings, fixtures and sources are recorded before any claim.

## Complete minimum workflow (target, not built)
1. Open a local CSV or Parquet file without changing it.
2. Choose filters, duplicate keys and join keys.
3. Preview the rows that would be removed or changed, with counts, and the type decision for each column. The user can override a type before export.
4. Export a new file and a machine-readable check report: input and output row counts, removed rows, key collisions and type decisions.
Nothing is uploaded. Preview, check and export are free.

## Comparative benchmark and release gate (not run)
The registry's `next_test` is to benchmark representative files on target hardware and compare task time, query correctness and memory with spreadsheets and desktop data tools. Before any run, this brief must define: a synthetic fixture with stated sizes, including malformed rows, duplicates, mixed types and a join with a key collision; the task script; incumbent versions and configurations; the scoring; and the thresholds. Thresholds are not set yet.

Gate, per the superiority contract in [WORKFLOW_SUPERIORITY_V2.md](../WORKFLOW_SUPERIORITY_V2.md): no critical safety regression, at least 30% lower median task time or a measured outcome gap that the incumbents cannot reach, and failures recorded with the results. Until measured, the advantage stays a hypothesis.

## Stop condition
From the registry: stop if target users prefer scripts or existing tools and cannot name a repeated workflow worth licensing. Also stop if the benchmark misses the gate. Then park the idea or merge it into another mode, and record the result, negative or not.

## Distribution and pricing
Hypotheses only. The registry's $99/year price is unvalidated, and price, trial, tax and payout are owner decisions. No keyword volume was measured; the search phrase in the top-250 list is a hypothesis.

## Owner decisions
1. Product name: "Table Cleaner" is a working name. Check Store name availability before any reservation.
2. Permission to install comparison tools for the benchmark. DuckDB and LibreOffice are downloads, and the source and size are stated when asked.
3. Price and packaging, after the benchmark.

## Scaffold status (2026-12-24)
- Generated with `python3 tools/foundry.py new table-cleaner --name "Table Cleaner"`. The starter counts Unicode text elements; that is template code, not the product.
- Not listed on the website: `site.listed` is false, with the reason "hold". No Store step has been taken.
- Art: missing. Codex image generation was not available on this PC, so no icon was made and no placeholder was used.
- Checks are recorded in [apps/table-cleaner/PRODUCT.md](../../../apps/table-cleaner/PRODUCT.md#scaffold-checks).
