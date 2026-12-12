# Port Lens

Status: prototype; no signed installer or release approval.

Display a snapshot of Windows TCP and UDP endpoints with PID and best-effort process name; filter by port, address or process.

## Acceptance
- Run Windows' built-in netstat.exe from SystemDirectory with fixed arguments -ano; no shell, elevation, packet capture, remote probes or process termination.
- Parse TCP, UDP, IPv4, IPv6 and localized state text; ignore headers/malformed lines. Display owning PID and best-effort process name (may exit or be inaccessible).
- Refresh explicitly with timeout; filter a captured snapshot. No background collection, export, network transmission or admin privileges.
- Paid hypothesis: history, differential snapshots and project filters; basic port ownership remains free.

## Release evidence
Pending Windows x64/ARM64 build and real UI, Narrator, DPI, AOT, icon, localization, installer, signing, updates and customer validation. Unit test source exists; execution must be verified in CI. No telemetry, account, backend, entitlement, or public release.

## Next competitive milestone (not implemented)
Baseline: Sysinternals TCPView; netstat; Resource Monitor.

On-demand diagnostic decision tree: bound listener, process identity, IPv4/IPv6 mismatch, excluded ranges where available, privilege/visibility uncertainty; copy redacted evidence and next safe steps; no automatic process kill.

Acceptance: 20 seeded bind/connect failure cases: >=90% correct cause or explicit unknown, zero destructive remediation; median diagnosis <=30s.

Free: Port diagnosis, endpoint snapshot and safe report. Pro hypothesis: Project watchlists and bounded history/diff.

Evidence: [portfolio strategy](../../docs/products/COMPETITIVE_STRATEGY.md). Current source remains a prototype; the above is not a completed feature list.
