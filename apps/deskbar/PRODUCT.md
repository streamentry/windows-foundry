# QuietBar Travel

Status: prototype; no production release or measured competitive advantage.

## Implemented slice
A native window showing local clock, battery charge/power status, physical memory load and CPU utilization calculated from successive Windows GetSystemTimes snapshots. User may pause polling; no network or background telemetry. Polls every 2 seconds while enabled; no taskbar injection, scripts, system setting changes or external dependency.

## Pending
Compact always-on-top/appbar behavior, per-monitor/fullscreen handling, event-driven battery updates, accessible visual customization, multi-processor-group qualification, resource/energy benchmark. CPU display is a sampled estimate for the processor group covered by the API, not an all-machine guarantee.

## Evidence gate
See [V2 brief](../../docs/products/briefs/02-deskbar.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.
