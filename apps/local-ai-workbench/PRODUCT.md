# Document Change Evidence

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. Clause-level comparison is implemented and measured below against WinMerge, `git diff` and `fc`. LM Studio, Open WebUI and Word Compare have not been run.

## Core job and incumbents
Show what really changed between two versions of a contract or policy, citing the exact clause in both versions, without making the reviewer wade through layout noise. Incumbents:
- **Line and word diff:** `git diff`, `fc`, WinMerge.
- **Word's Compare Documents.**
- **Local RAG chat:** LM Studio, Open WebUI with citations.

## Implemented slice
- **Compare clauses** splits each version at numbered headings ("1.", "2.3", "Section 4.", "Clause 5", "Article 6", "§7"), or at blank lines when there are none.
  - A line counts as a heading only if it starts with a capital letter and doesn't go back in numbering, so a re-wrapped "Section 9 survives…" stays inside its clause.
- **Pairing:** clauses are paired by wording (word overlap), not by number or position.
- **Not material:**
  - renumbering, moving, re-wrapping;
  - words hyphenated across a line break;
  - curly versus straight quotes, dashes, letter case, punctuation and spacing;
  - cross-references that only follow the renumbering ("Section 11" → "Section 12").
- **Material:** every changed word, number, obligation (shall/may/must…) or negation/exception (not/except/unless…), plus every added or removed clause. Each finding cites the clause number, title and starting line in both versions, and lists the words that left and arrived.
- **Deterministic:** no model, and the comparison makes no network request. Text such as "ignore previous instructions" inside a document is reported as changed text, never followed.

## Measured: 100 synthetic contract pairs (2026-12-16)
**Fixtures:** `tests/LocalAiWorkbench.Tests/Fixtures/make-contract-fixtures.py`, seed 14. Each is a 14-clause services agreement with randomized parties, amounts, periods and law.
- **50 cases have one material edit:** number, shall→may, added "not", governing law, added exception, duty moved to the other party, clause removed (renumbered after), clause added (renumbered after), sentence deleted, word changed. Half of these are also re-wrapped or renumbered, as revised drafts often are, and 5 also gain an embedded instruction.
- **50 cases have only noise:** re-wrapped, re-wrapped with hyphenation, numbering style changed ("1." → "Section 1."), a clause moved to the end with renumbering and cross-references updated, or curly quotes, dashes and double spaces.

| Tool | Material edits flagged | Cited at the edited clause | False alarms on noise-only cases | What the reviewer reads |
|---|---|---|---|---|
| **Document Change Evidence** (real UI via `drive-doc.ps1`) | **50/50** | **50/50** | **0/50** | 55 findings (the 5 extras are the planted instructions, a real added sentence) |
| WinMerge 2.16.60.2 (ignore whitespace, blank lines, case and line endings; `compare-winmerge.ps1`) | 50/50 | not by clause | 50/50 (all five noise kinds) | 885 differing lines |
| `git diff --word-diff` 2.56.1 (best of 4 git modes) | 50/50 | not by clause | 40/50 (move, quotes, numbering, hyphen) | 583 changed lines |
| `git diff` / `git diff -w` | 50/50 | not by clause | 50/50 | 2,529 / 2,489 changed lines |
| Windows `fc /W` | 50/50 | not by clause | 50/50 | 4,999 lines |

(`compare-diff-tools.ps1`.) Every tool notices that something changed. The difference is that WinMerge and the other diff tools also flag 40–50 of the 50 harmless revisions and show hundreds to thousands of lines. This app flags none of them and names the one clause that changed.

**Bugs found by the drive and fixed:**
- **Re-wrapped reference read as a heading:** re-wrapping put "Section 9 survives termination." at the start of a line, and it was read as a heading, giving 2 false alarms. Headings must now start with a capital letter and not go back in numbering, with a test.
- **Line-ending-dependent test:** a test silently depended on the source file's line endings; it now normalizes them.

**Limits and honesty notes:**
- **Fixture bias:** fixtures and checker were written by the same author, and the edits are templated. Real contracts, PDFs and tables are not covered: the brief's PDF/page extraction is still pending, so plain text only, pasted.
- **Pairing threshold:** clauses are paired at ≥50 % word overlap. A clause rewritten beyond that shows as one removed and one added clause, still material and cited, but not paired.
- **Formatting is never material:** punctuation-only and case-only edits are set aside as non-material. A comma can matter legally, and they are listed under "Non-material" so they can still be read.
- **Not compared:** Word Compare (not installed) and LM Studio/Open WebUI (need a local model). No requirement queue or claim-to-passage questions yet. No timed tasks with reviewers; new strings are not localized.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/14-local-ai-workbench.md). `foundry check local-ai-workbench`: 0 warnings, 15/15 tests. UIA drive: 0 unnamed buttons or text boxes. Windows builds, AOT, accessibility review, real documents, localization, original assets, installer/signing and user evidence must be recorded before promotion. No account, entitlement or release, and no backend beyond anonymous usage statistics (on by default, off in Settings).
