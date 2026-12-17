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

## Port Doctor diagnosis slice (2026-12-15)
Implemented:
- Typed verdicts: InUse, Reserved, AddressMismatch, ListenerPresent, NoListener, NoConflictObserved and Unknown. Every Unknown states its reason; NoConflictObserved never claims availability.
- Excluded port ranges from read-only `netsh interface ipv4|ipv6 show excludedportrange protocol=tcp|udp`. Parsing ignores the localized header text. A bind inside a range is reported as Reserved with the 10013 (WSAEACCES) explanation. TCPView and `netstat` do not show these ranges.
- Bind rules measured on real Windows sockets: an exact address match fails with 10048, while a specific address beside a wildcard depends on SO_EXCLUSIVEADDRUSE (10013 or success), so it is reported as Unknown with both outcomes explained. An IPv6-only `[::]` listener does not block or accept IPv4; netstat lists dual-mode sockets under both families.
- Connect diagnosis spots the `localhost`/IPv6 trap (for example a server on `[::1]` reached through `127.0.0.1`). Localized listener states are recognized through the language-independent foreign port `:0`. PID 4 points to HTTP.sys with `netsh http show servicestate`.
- Safe next checks only (no kill, firewall or reservation changes, nothing remote). The plain-text case report is copied only when you choose Copy report; Refresh has F5.

Evidence (Windows 11 Pro 26200 x64, .NET SDK 10.0.405):
- `foundry.py check port-lens`: 0 warnings, 34/34 tests.
- Seeded 30-scenario fixture from the V2 brief: 30/30, with 0 wrong observed verdicts and no destructive advice. Caveat: the same author wrote the fixture and the code.
- Negative result: the first rules expected InUse for specific-beside-wildcard binds and Unknown for `[::]`-only rows. Real-socket ground-truth tests (`RealSocketGroundTruthTests`) disproved both, and the rules and fixture were corrected to the measured Winsock outcomes. These tests open loopback sockets, run real netstat/netsh, diagnose, then perform the real bind or connect. The excluded-range 10013 test skips here because this PC has no ranges, so it needs a Hyper-V/WSL machine or CI.
- The real UI was driven through Windows UI Automation: Refresh (2.8 s) → Port → TCP connect → Diagnose produced AddressMismatch for a real `[::1]`-only listener, with owner name and Copy report enabled. Fixed a defect found there: the Refresh button had an empty accessible name.

Not yet measured: the brief's 30%-faster median versus TCPView+netstat/netsh needs timed trials with real developers; no user has tried it. Also pending: Narrator walkthrough, DPI, ARM64, WSL/container forwarding diagnosis and the installer. The status stays prototype.
