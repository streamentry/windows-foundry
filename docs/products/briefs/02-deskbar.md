# 2. QuietBar Travel

State: event-driven slice implemented; own CPU time 93 % (visible) and 98 % (minimized) lower than the previous build in 5-minute runs (apps/deskbar/PRODUCT.md, 2026-12-16). YASB skipped by owner. Against TrafficMonitor 1.86 Lite defaults (2026-12-17, one 5+5 min run): CPU 66 % lower visible and 99 % lower minimized (matched 3 s run: 58 % and 95 %; Native AOT: 55 % and 96 %), but working set 3-4.5x higher (AOT 109 vs 37 MB; private 70 vs 9 MB, structural to WinUI). AOT publish output is missing app .pri/.xbf and crashes at launch (platform fix pending). Battery traces and user setup task not run. Reviewed 2026-12-12. Original product identity: deskbar.

## Target customer
Laptop users who dock and undock daily

## Verified baseline
YASB has interactive first-run setup, per-monitor configuration and fullscreen hiding; visual setup alone is a weak claim.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://docs.yasb.dev/latest/installation
- https://docs.yasb.dev/latest/configuration

## Job and proposed advantage
Adaptive glanceable laptop status with an explicit power and distraction budget.

## Complete minimum workflow
Four default widgets; actionable battery/connection/mic state; no network widgets by default; event-driven updates, sleep when hidden, visual per-context layout, reduced-motion and accessible names. Show which widget consumes resources.

## Comparative benchmark and release gate
Compare against configured YASB over 8h battery and AC traces; >=30% lower added CPU time or energy on matched widgets, no missed critical state changes, 5/5 users configure desired layout in <=60s.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: lightweight Windows battery status bar; laptop status bar without scripts.

Free core; $9.99 optional context packs only after demand.

## Stop condition
Hold if no measured resource or usability advantage.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
