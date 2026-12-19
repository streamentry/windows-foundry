# Model routing and delegation

> Load on demand: before planning multi-step work, spawning sub-agents or choosing a model or effort level. Part of the agent contract; the core rules in [AGENTS.md](../../AGENTS.md) always apply.

## Model routing (maximize accepted work per dollar)
Goal: the most *accepted* work (passing checks, merged, no rework) per token and dollar. A cheap model that needs a redo costs more than the right model once. Route each task to the cheapest tier that will get it right first time.

| Tier | Claude Code | Codex | Use for |
| --- | --- | --- | --- |
| Plan / think | Opus (`model: opus`) | largest model | Planning and decomposing work, architecture and shared/platform changes, competitive and product decisions, security, AOT, release gating, cross-app review, final review of sub-agent diffs, debugging non-obvious failures. |
| Build | Sonnet (`model: sonnet`) | mid model | Implementing a planned change inside one app: multi-file features, non-trivial tests, refactors, localization passes, DESIGN.md/PRODUCT.md drafting from a clear brief, site entries. |
| Mechanical | Haiku (`model: haiku`) | Luna | Read-only searches and inventories, single-file edits, renames, generator boilerplate, lint/format fixes, straightforward tests, ROADMAP/PRODUCT status updates, running checks and summarizing output. |

- **Plan once, execute cheaply.** Opus writes the plan and the briefs; Sonnet and Haiku execute them. Opus should not do bulk typing, file sweeps or log reading that a cheaper tier can do from a good brief.
- **Brief precisely.** Each brief names the target files, the app boundary, acceptance criteria, the checks to run and what not to touch. A vague brief wastes the savings. If you cannot write a clear brief, the task still needs Opus thinking.
- **Run independent work in parallel** in one message, each sub-agent scoped to disjoint files. Never have two writers on the same files.
- **Keep context small.** Delegate wide reads and searches so only conclusions return to the Opus context. Read file ranges, not whole large files. Don't re-read files just edited or re-derive settled decisions.
- **Don't over-delegate.** A task of a few tool calls whose target is known is cheaper done directly than briefed to a sub-agent.
- **Verify before accepting.** The planning agent reviews the diff and check results; a sub-agent's report is not evidence on its own.
- **Escalate, don't retry.** If a sub-agent fails twice or the task proves ambiguous, move it up one tier (Haiku → Sonnet → Opus) instead of retrying at the same tier. Note recurring escalations so future routing starts at the right tier.
- Effort level follows the same rule: low effort for mechanical work, higher only where reasoning quality changes the outcome.
