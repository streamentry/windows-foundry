# 20. Port Doctor

State: bind/connect verdicts implemented and measured on 80 live Windows cases (67 correct, 13 explicit unknown, 0 wrong; apps/port-lens/PRODUCT.md, 2026-12-15). TCPView and timing comparison not done. Reviewed 2026-12-12. Original product identity: port-lens.

## Target customer
Local developers using containers, WSL and development servers

## Verified baseline
TCPView shows endpoint ownership and state; Microsoft documents excluded-port bind errors in some Windows Server cases and commands to inspect ranges.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://learn.microsoft.com/en-us/sysinternals/downloads/tcpview
- https://learn.microsoft.com/en-us/troubleshoot/windows-server/networking/error-10013-wsaeacces-is-returned
- https://learn.microsoft.com/en-us/troubleshoot/windows-client/printing/windows-11-rpc-connection-updates-for-print

## Job and proposed advantage
Explain why a specific local bind or connection failed, with evidence and uncertainty, rather than list sockets.

## Complete minimum workflow
Select bind vs connect, protocol, address/family and port; correlate listeners, wildcard bindings and exclusions; distinguish observed conflict from hypothesis; show safe next checks for IPv6, containers/WSL and stale snapshots; export sanitized case report. Read-only by default, never terminate process, change exclusions/firewall or probe remote hosts.

## Comparative benchmark and release gate
30 seeded Windows scenarios, including TCP/UDP, wildcard, IPv6, inaccessible PID, exclusion and no evidence; >=95% supported cases diagnosed correctly or unknown with reason, zero destructive actions and 30% faster median vs TCPView+netstat/netsh.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: Windows port 3000 already in use; WSAEACCES 10013; localhost connection refused Windows.

Free diagnosis and report; $14.99 repeatable project watchlists and bounded local history.

## Stop condition
Stop if explanations are frequently wrong or native commands are sufficient.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
