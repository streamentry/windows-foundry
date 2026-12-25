# Port Lens

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met.

Display a snapshot of Windows TCP and UDP endpoints with PID and best-effort process name; filter by port, address or process.

## Acceptance
- Run Windows' built-in netstat.exe from SystemDirectory with fixed arguments -ano; no shell, elevation, packet capture, remote probes or process termination.
- Parse TCP, UDP, IPv4, IPv6 and localized state text; ignore headers/malformed lines. Display owning PID and best-effort process name (may exit or be inaccessible).
- Refresh explicitly with timeout; filter a captured snapshot. No background collection, export or admin privileges, and no network transmission beyond anonymous usage statistics (off in Settings).
- Paid hypothesis: history, differential snapshots and project filters; basic port ownership remains free.

## Release evidence
Pending Windows x64/ARM64 build and real UI, Narrator, DPI, AOT, icon, localization, installer, signing, updates and customer validation. Unit test source exists; execution must be verified in CI. No account, entitlement or public release, and no backend beyond anonymous usage statistics (on by default, off in Settings).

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
- Excluded port ranges from read-only `netsh interface ipv4|ipv6 show excludedportrange protocol=tcp|udp`. Parsing ignores the localized header text. A bind inside a range is reported as Reserved with the 10013 (WSAEACCES) explanation (since 2026-12-24 only for ranges without an asterisk, see "Port error 10013"). TCPView and `netstat` do not show these ranges.
- Bind rules measured on real Windows sockets: an exact address match fails with 10048, while a specific address beside a wildcard depends on SO_EXCLUSIVEADDRUSE (10013 or success), so it is reported as Unknown with both outcomes explained. An IPv6-only `[::]` listener does not block or accept IPv4; netstat lists dual-mode sockets under both families.
- Connect diagnosis spots the `localhost`/IPv6 trap (for example a server on `[::1]` reached through `127.0.0.1`). Localized listener states are recognized through the language-independent foreign port `:0`. PID 4 points to HTTP.sys with `netsh http show servicestate`.
- Safe next checks only (no kill, firewall or reservation changes, nothing remote). The plain-text case report is copied only when you choose Copy report; Refresh has F5.

Evidence (Windows 11 Pro 26200 x64, .NET SDK 10.0.405):
- `foundry.py check port-lens`: 0 warnings, 34/34 tests.
- Seeded 30-scenario fixture from the V2 brief: 30/30, with 0 wrong observed verdicts and no destructive advice. Caveat: the same author wrote the fixture and the code.
- Negative result: the first rules expected InUse for specific-beside-wildcard binds and Unknown for `[::]`-only rows. Real-socket ground-truth tests (`RealSocketGroundTruthTests`) disproved both, and the rules and fixture were corrected to the measured Winsock outcomes. These tests open loopback sockets, run real netstat/netsh, diagnose, then perform the real bind or connect. The excluded-range 10013 test skips here because this PC has no ranges, so it needs a Hyper-V/WSL machine or CI.
- The real UI was driven through Windows UI Automation: Refresh (2.8 s) → Port → TCP connect → Diagnose produced AddressMismatch for a real `[::1]`-only listener, with owner name and Copy report enabled. Fixed a defect found there: the Refresh button had an empty accessible name.

Not yet measured: the brief's 30%-faster median versus TCPView+netstat/netsh needs timed trials with real developers; no user has tried it. Also pending: Narrator walkthrough, DPI, ARM64, WSL/container forwarding diagnosis and the installer. The status stays prototype.

## Measured real-socket regression set and connection-list comparison (2026-12-19)
Ported from the unmerged `products/port-doctor-verdicts` branch: its 80-case real-socket method, harness and raw results, plus its comparison with reading a connection list (TCPView or `netstat -ano`). Its second diagnosis engine and UI changes were not ported; main's verdicts and API stay as they are.

What was added:
- `tests/PortLens.Tests/Fixtures/measure-port-scenarios.cs.txt`: the harness, adapted to main's `PortDiagnosis.Analyze`. It records each scenario's netstat rows (holder PID written as 4242), the real default and exclusive bind or connect result, and main's verdict. One scenario was added: `0.0.0.0` + v6-only `[::]` as two separate sockets.
- `Fixtures/measured-2026-12-19.tsv`: re-measured on Windows 11 Pro x64, .NET SDK 10.0.405, with no excluded port ranges, 10 + 1 scenarios × 8 probes = **88 cases**. `Fixtures/measured-2026-12-15.tsv` is kept unchanged from the branch's earlier run (80 cases, made with a different engine; only its Winsock outcomes are used).
- `MeasuredScenarioTests`: 88 data-driven cases replay the recorded snapshot through main's `Analyze`. They assert the recorded verdict and that no definite verdict contradicts Winsock, check that all 80 outcomes of the earlier run reproduced, and fix the scores below. There are no live sockets, so the tests are deterministic on CI.

**Bug found in main and fixed.** One dual-mode `[::]` TCP listener appears as `0.0.0.0:P` and `[::]:P` rows of one PID. Main reported **InUse (10048)** for a new `0.0.0.0` or `[::]` bind beside it, but both binds really succeed (default and exclusive, on both runs): 2 wrong verdicts out of 88. Two separate wildcard sockets produce identical rows, and then the same binds fail with 10048 (the added scenario). That case is now **Unknown**, with both explanations. PID 4 (HTTP.sys) is outside the measurement and keeps InUse. UDP dual-mode was not measured, so this change applies to TCP only.

| Real-socket cases, main after the fix | Correct definite verdict | Unknown, other outcome measured | Unknown, not needed here | Wrong |
|---|---|---|---|---|
| All 88 cases (2026-12-19) | 68 | 11 | 9 | **0** |
| The branch's 80 cases | 64 | 9 | 7 | **0** |

"Not needed here" means this data set never showed another outcome. Examples: a specific bind under a non-exclusive wildcard holder, or `[::]` beside an IPv4 holder, which fails only if the new server enables dual-mode (not probed). They are hedges by design, not errors. The branch's own engine reported 67 correct and 13 unknown on its 80 cases. It answered several of these hedges definitively, but it also called a bind under a dual-stack listener "depends", so the counts are not directly comparable.

**Against reading a connection list (TCPView / `netstat -ano`).** The model is the usual reading: if the port is listed for the protocol, a bind fails and a connect works; otherwise the reverse. Scored on the same measured outcomes:

| | Right | Right for one socket option only | **Wrong** |
|---|---|---|---|
| List reading, branch's 80 cases | 53 | 5 | **22** (matches the branch's 53/5/22) |
| List reading, all 88 cases | 59 | 5 | **24** |
| Port Doctor (main), all 88 | 68 definite | 20 Unknown with reason | **0** |

Of the 24 cases list reading gets wrong, Port Doctor answers 12 definitively and correctly and marks 12 Unknown. Most of them are address-family cases: an IPv4 listener does not block an IPv6 bind, and `::1` is refused when only `127.0.0.1` listens.

**Not verified.**
- TCPView itself was not installed or launched. The list-reading model assumes it shows the same rows as netstat.
- No live excluded-range case: this PC has none, and creating one needs administrator rights.
- No timed tasks with people.
- No dual-mode probe socket or UDP dual-mode holder.
- WSL/container forwarding is still an open item.
- Single PC and single Windows build. The fixture author also wrote the scoring rules.

## Port error 10013: measured causes (2026-12-24)
Run with `tests/PortLens.Tests/Fixtures/measure-port-10013.ps1.txt`, as administrator, on two GitHub-hosted machines: Windows 11 Enterprise 10.0.26200 (ARM64) and Windows Server 2025 10.0.26100 (x64). Both gave the same results ([run](https://github.com/streamentry/windows-foundry/actions/runs/51542829362); its logs expire, so the results are copied here).

| Case (TCP, IPv4) | Bind or connect result | In `netstat -ano` |
|---|---|---|
| Port in a range reserved by a program (`CreatePersistentTcpPortReservation`, no asterisk in netsh) | 10013; Node.js `EACCES: permission denied`; Python `WinError 10013` | No |
| Port in an administered exclusion (asterisk in netsh) | **Opens normally** (.NET default and exclusive, Node.js, Python) | No |
| Same address and port already bound, exclusive or not | 10048 | Yes |
| `127.0.0.1` beside an exclusive `0.0.0.0` listener | 10013 | Yes |
| `0.0.0.0` beside an HTTP.sys listener | 10013 | Yes, PID 4 |
| Outgoing connection blocked by a Windows Firewall rule | 10013 on connect | Not checked |

- `net stop winnat` and `net start winnat` released both 100-port dynamic ranges on each machine.
- Adding an administered exclusion inside a range that is already reserved fails with "The process cannot access the file because it is being used by another process."
- `netsh interface ipv4 set dynamicport tcp start=49152 num=16384` is accepted.

**Two defects this shows in 1.0.0, fixed in source on 2026-12-24 but not in a released version (1.0.1 is prepared, not submitted):**
1. A port in an administered exclusion is reported as Reserved with 10013, but the bind succeeds. Scenario 8 of the seeded fixture expected the wrong verdict. Now only ranges without an asterisk give Reserved; an administered one is a note under Limits and the other checks decide.
2. For PID 4 (HTTP.sys) the summary predicts 10048; the measured error is 10013. The verdict InUse was right and stays; the text now names 10013 for TCP. UDP rows of PID 4 are not measured and keep the old text.

Checked in the running app on 2026-12-25 with `tests/ui/verdicts.ps1`: the installed 1.0.1 test package (x64, Windows Server 2025) gave the verdict that a real bind confirmed for an administered exclusion, an HTTP.sys port, an ordinary listener and a free port ([run](https://github.com/streamentry/windows-foundry/actions/runs/51726306806)). ARM64 is built, not run.

Not tested: Docker Desktop, WSL, UDP, IPv6, a home PC, and whether an exclusion or the dynamic range survives a restart.

The public guide `/windows/guides/socket-access-forbidden-10013/` uses these results (`site/src/data/guides.ts`). Update both together. Its note about the two mistakes in 1.0.0 stays until a fixed version is live in the Microsoft Store.

## Finding and stopping the program on a port: measured (2026-12-25)
Run with `tests/PortLens.Tests/Fixtures/measure-kill-port.ps1.txt`, as administrator, on two GitHub-hosted machines: Windows 11 (ARM64) and Windows Server 2025 (x64). Find commands ran in Command Prompt and both PowerShells (5.1 and 7), `taskkill` with every option in Command Prompt, and the Git Bash rows in Git Bash. Both gave the same results ([run](https://github.com/streamentry/windows-foundry/actions/runs/51634475809); its logs expire, so the results are copied here). The servers were small Node.js programs.

| Case | Result |
|---|---|
| `netstat -ano \| findstr :3830` with a server on 3830, a client of it and a server on 38301 | Lists all three; `findstr ":3830 "` too, because a space separates search words |
| The same with `findstr LISTENING \| findstr /c:":3830 "` | Lists only the server, in cmd and both PowerShells |
| `for /f "tokens=5" %a in ('netstat -aon ^\| findstr :3830') do taskkill /f /pid %a` | **Stops the server, its client and the server on 38301** |
| `taskkill /pid N` on a server that shares a terminal | Refused: "This process can only be terminated forcefully (with /F option)"; `/f` works |
| `taskkill /pid N` on a server with its own (hidden) console window | Works without `/f` |
| New bind right after the server was stopped, also with a TIME_WAIT row | Opens |
| `Get-NetTCPConnection -LocalPort N` after the server closed a connection | Also returns PID 0; `Stop-Process` then reports "Cannot stop process "Idle (0)"" but stops the server. With `-State Listen` there is no error |
| One Node.js server on `::` | Two rows in netstat, one in `Get-NetTCPConnection` |
| Two programs on one port, `127.0.0.1` and `::1` | The PowerShell one-liner stops both |
| Server restarted by a watcher script | Stopping the server: back within 2 seconds with a new PID. `taskkill /pid <watcher> /t /f`: both gone |
| Git Bash: `taskkill /pid N /f` | "Invalid argument/option - 'C:/Program Files/Git/pid'"; `//pid N //f` and `tasklist //fi "PID eq N"` work. `kill -9 N`: "No such process" |
| PID 4 (HTTP.sys) | `taskkill /f` as administrator: "Access is denied" |
| Standard user, own program | Found and stopped |
| Standard user, program of another user | PID and name are shown; `taskkill /f` and `Stop-Process -Force`: "Access is denied"; `netstat -b` needs elevation |
| UDP | No LISTENING row; `netstat -ano -p udp` shows the PID |

Demand, read on 2026-12-24 and 2026-12-25: two Stack Overflow questions with 6.4M (48198) and 4.1M (39632667) views; Google completes "kill process on port windows" in ten ways, among them powershell, cmd, windows 11 and git bash (no volumes).

Not tested: Docker Desktop, WSL, a home PC, Windows in another language, nodemon, pm2 and similar tools.

The public guide `/windows/guides/find-kill-process-using-port/` uses these results (`site/src/data/guides.ts`). Update both together.
