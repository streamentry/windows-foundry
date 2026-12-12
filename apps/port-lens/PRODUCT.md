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

## V2 product target (supersedes previous generic differentiator; not implemented)

Explain why a specific local bind or connection failed, with evidence and uncertainty, rather than list sockets.

Select bind vs connect, protocol, address/family and port; correlate listeners, wildcard bindings and exclusions; distinguish observed conflict from hypothesis; show safe next checks for IPv6, containers/WSL and stale snapshots; export sanitized case report. Read-only by default, never terminate process, change exclusions/firewall or probe remote hosts.

Benchmark: 30 seeded Windows scenarios, including TCP/UDP, wildcard, IPv6, inaccessible PID, exclusion and no evidence; >=95% supported cases diagnosed correctly or unknown with reason, zero destructive actions and 30% faster median vs TCPView+netstat/netsh.

Free diagnosis and report; $14.99 repeatable project watchlists and bounded local history.

Full research: [Port Doctor](../../docs/products/briefs/20-port-lens.md). No promotion of prototype status until real evidence.


## Additional functional slice
Added TCP/UDP loopback/wildcard bind and TCP connect snapshot diagnosis with explicit evidence and unknowns. Not excluded-range inspection, active probes or WSL/firewall diagnosis. Windows/test/benchmark evidence remains pending.
