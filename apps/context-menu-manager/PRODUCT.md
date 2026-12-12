# Explorer Doctor

Status: prototype; no production release or measured competitive advantage.

## Implemented slice
Read-only inventory of supported legacy shell verbs and context-menu handlers in selected well-known HKCU/HKLM Classes roots, with scope, class, registry path, display label and valid handler CLSID when present. Search and inspect evidence. Does not load handlers, read/execute command lines, modify registry, claim modern packaged entries are inventoried, or infer causation from presence alone.

## Pending
Measured right-click timings, attribution to publisher, supported edit/restore and portable support profiles (#13). No admin privileges, shell injection or registry modifications.

## Evidence gate
See [V2 brief](../../docs/products/briefs/04-context-menu-manager.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.


## Idea #13 functional slice
Generate a portable, reviewable JSON profile from observed legacy registrations; compare with an explicitly pasted baseline by scope, class, verb/handler type and identity. No raw registry paths, command arguments or automatic edits. Baseline-only means not observed, not necessarily removed; skipped scope is flagged. Still pending supported reversible edits, publisher attribution and actual multi-machine comparison qualification.
