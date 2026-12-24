# Invoice Inbox design system

> **The ledger stub.** Signature: evidence stub. Hue: ledger green.

Status: target design, not yet implemented or tested in the app. Shared rules are in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md); this file covers only what makes this app itself. Elements that depend on a feature still pending in [PRODUCT.md](PRODUCT.md) ship with that feature, not before.

## Concept
A bookkeeper trusts a number when the paper it came from is stapled to it. Here every extracted field keeps its stub: a thin rule back to the exact line it was read from. The month closes when every stub is reviewed. The feeling is a ruled ledger: green, quiet, exact.

## Signature element
Every field in the review row has an **evidence stub**: the source line quoted beside the value, joined by a hairline rule, with page or line number. A missing value is an empty stub with a dotted rule and `Not found`, never a blank cell. Selecting a field highlights its source; editing it marks the stub `Entered by you`.

## Color
| Role | Light | Dark | Lowest measured contrast |
| --- | --- | --- | --- |
| Accent: text, icons, signature | `#276747` | `#8FDBB0` | 5.9:1 light, 8.1:1 dark |
| Text on accent fill | `#FFFFFF` | `#1B1B1B` | 6.7:1 light, 10.6:1 dark |
| Tint: selected or signature background | `#E6F5EC` | `#1C3527` | Included in the accent row |

Green marks reviewed rows and the evidence rule. Items to review use the caution icon and the word `Review`. Green never means that an amount is correct, only that a person approved it.

## Layout and type
- Ledger table: supplier, date, invoice no., total, state. The evidence pane stays docked on the right.
- Confirm form: beside the list it takes 2 parts of the width to the list's 1, but at least 440 px while the list keeps at least 160 px. At 720 px and at 683 px its title (the file name on one line, trimmed at the end, with the full name in a tooltip), the five values, and Confirm and Skip all show without scrolling, in every language tested (seven languages, `tests/ui/long-labels-locales.ps1`). Compact spacing applies below 660 px of client width or 700 px of client height, so a 720 px window uses it: 12 px page margins and column spacing, 6 px rows and 4 px between fields. At 640 px wide and at 720 × 688 the title, the five values and the pinned buttons still show without scrolling in every language tested (`tests/ui/long-labels-small-windows.ps1`). Regular spacing (24 px margins, 16 px column spacing, 8 px rows, 6 px fields) applies to taller windows and is gated at 1024 × 788 (`tests/ui/layout-gates.ps1`). A window 640 px tall (1280 × 720 maximized) scrolls its fields, with Confirm and Skip pinned below them; the owner accepted scrolling there on 2026-12-24.
- Amounts are right-aligned with tabular figures and keep their original currency. No invented totals across currencies.
- Rows that need review come first, then approved, then unreadable. Unreadable rows stay in the count.
- Moving files is a separate step with its own preview: from, to, conflict.

## States and motion
- Empty: one ruled empty ledger page and `Choose this month's invoice folder. Nothing is moved.`
- Conflict: same invoice number with different totals opens as a pair, side by side.
- Interrupted move: a full-width notice with `Recover last batch` before anything else can start.
- Motion: an approved row settles in 150 ms and focus goes to the next row to review.

## Voice
- Bookkeeper's tone: `12 ready, 3 to review, 1 unreadable.`
- Show uncertainty: `Two possible dates found.`
- No accounting or tax advice, and no `verified` without a person.

## Logo and art
Generate with Codex image generation under the AGENTS.md rules. Status: icon drawn and exported, not yet used by the app; see [assets](assets/README.md). Hero and store art not generated.

**Logo prompt:** Deep green tile; a tall pale sheet above and a short light-green stub below, separated by a zigzag torn gap. Flat app-icon artwork, centered, bold geometric shapes, at most three colors (`#276747`, `#8FDBB0` and one neutral), generous margin, plain background, no text, letters, gradients, gloss or fine detail.

**Hero and store art prompt:** Still life of green ruled ledger paper, a brass spike holding blank slips and a straight ruler, raking window light, quiet and orderly, slips without writing. Accent color close to `#276747`. No text, logos, interface or recognizable people.

**16 px test:** the silhouette alone must still read as: sheet with a torn-off stub below it.

## Avoid
- Money bags, coins and dollar signs
- Robots or sparkles that imply guessed data
- Folder-with-arrow logos from generic organizers

## Design acceptance
- For any value, the source line is visible in one action or less.
- A missing field cannot be mistaken for zero or approved, also in grayscale.
- A month of 30 invoices can be reviewed with the keyboard only.
- The shared checks in [DESIGN_SYSTEM.md](../../docs/DESIGN_SYSTEM.md#acceptance-for-every-app) pass on the real UI.
