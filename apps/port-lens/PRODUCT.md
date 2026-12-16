# Port Lens

Status: prototype; no signed installer or release approval. Measured bind/connect verdicts on 80 live Windows cases are recorded below. TCPView has not been compared, and there is no real-user evidence.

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

## Measured verdicts (2026-12-15)
Diagnose now gives one **verdict with its cause**, naming the process (PID and name) and the Windows error code to expect:

| Situation | Verdict |
|---|---|
| Bind, port inside an excluded range | **Reserved**: access denied (10013) even though nothing listens. Ranges are read from `netsh interface ipv4/ipv6 show excludedportrange` with fixed arguments, read-only. |
| Bind, the same address is already bound | **In use** (10048), naming the program that holds it. |
| Bind, wildcard against specific address, or a dual-stack listener | **Depends on socket options**: the bind succeeds unless a program asks for exclusive use; then 10013 or 10048. Netstat cannot show that option. |
| Bind, nothing overlapping | **Nothing observed**: should succeed, not proven. |
| Connect, same-family listener | **Listener found** (named). |
| Connect, listener only on the other family (IPv4/IPv6) | **Refused**, with the fix: use the other loopback, or listen on both. |
| Connect, no listener | **Refused** (10061). |

When the excluded ranges cannot be read, this is stated as a limit instead of being assumed away. The existing `Analyze` call is kept.

**How the rules were measured.** Each scenario was staged with real sockets on Windows 11 Pro 26200 (i5-13420H). A separate holder process bound the socket, `netstat -ano` was snapshotted, and then a real bind was attempted (default and exclusive) or a real connect (5 s timeout).
- Scenarios: none, 127.0.0.1, 0.0.0.0, 0.0.0.0 exclusive, ::1, :: v6-only, :: dual-stack, 127.0.0.1 + ::1, and UDP on 127.0.0.1 and 0.0.0.0.
- 8 probes each: 80 cases.
- Raw results are in `tests/PortLens.Tests/Fixtures/measured-2026-12-15.tsv`; the harness source is next to them.

Findings that the old engine got wrong or left unstated:
- A default socket **can** bind 127.0.0.1:P while another program holds 0.0.0.0:P, and the reverse.
- If the holder used exclusive use, the same bind fails with **AccessDenied (10013)**, the same error as an excluded range.
- A dual-stack `[::]` listener shows as both `0.0.0.0` and `[::]` rows of one process and accepts both families.
- A v6-only `[::]` or `::1` listener refuses 127.0.0.1.

| 80 live cases | Correct definite verdict | Explicit unknown with reason | Wrong |
|---|---|---|---|
| Previous engine | 9 | 71 | 0 |
| **Measured verdicts** | **67** | **13** | **0** |

All 13 unknowns are binds whose outcome depends on exclusive-use options of the other program that netstat cannot show. In 6 of them the measured default and exclusive attempts gave different results.

**Incumbent comparison.** Built-in `netstat -ano` lists the same rows but never states a cause or an expected error code. It does not show excluded ranges, which needed a separate `netsh` command. Sysinternals TCPView 4.19 is now installed; see "Against reading a connection list" below. No timing comparison with people was run, so the brief's "30% faster than TCPView + netstat/netsh" is still unverified.

**Not verified live:** excluded ranges. This PC has none, and adding one needs administrator rights, so it was not done. Range handling is covered by parser tests on `netsh` output.

**App drive (UI Automation).** A holder process listened on 127.0.0.1:47600. Refresh read 104 endpoints. The verdicts were:
- bind 127.0.0.1: in use, naming PID and process, 10048;
- bind 0.0.0.0: depends on options;
- connect ::1: refused, family mismatch, with the fix "connect to 127.0.0.1";
- connect 127.0.0.1: listener found.

0 unnamed buttons, text boxes or combo boxes.

`foundry check port-lens`: 0 warnings, 28/28 tests (13 new verdict and parser tests built from the measured cases). The mojibake "1â€“65535" in an error message is fixed.
## Against reading a connection list, as with TCPView (2026-12-16)
TCPView and `netstat -ano` show the same thing: one row per socket, with protocol, local address, remote address, state and owning process. Neither says whether *your* bind or connect will work, so the user has to infer it. The usual reading is:
- port listed for that protocol → a bind will fail and a connect will work;
- port not listed → a bind will work and a connect will be refused.

That reading was scored against the same 80 measured cases (`Fixtures/measured-2026-12-15.tsv`) as Port Doctor's verdicts:

| 80 real-socket cases | Right | Right only for some socket options | **Wrong** |
|---|---|---|---|
| Reading the connection list (TCPView / netstat) | 53 | 5 | **22** |
| **Port Doctor** | 67 definite | 13 "depends", with the reason | **0** |

**Where list reading goes wrong.** All 22 cases involve the address:
- an IPv4 listener doesn't block an IPv6 bind, and vice versa;
- a connect to `::1` is refused when only `127.0.0.1` listens;
- a v6-only listener doesn't block IPv4.

Port Doctor answers 15 of those 22 definitely and correctly. For the other 7 it says the outcome depends on the other program's exclusive-use setting, which no list shows. The measurements confirm that this setting changes the answer: holding 0.0.0.0 exclusively turns a bind to 127.0.0.1 from success into access denied.

**Excluded port ranges.** Ranges reserved by Hyper-V, WSL or Docker make a bind fail with access denied (10013) while nothing is listed in TCPView. Port Doctor reads them with `netsh`. This PC has no excluded ranges, and creating one needs administrator rights, so this case is covered by unit tests only, not measured live.

**Not done.**
- TCPView 4.19 (winget `Microsoft.Sysinternals.TCPView`) was installed but **not launched**: its first run asks the owner to accept the Sysinternals licence. The list-reading model assumes TCPView shows the same socket rows as netstat, as its documentation describes.
- No timed tasks with people.