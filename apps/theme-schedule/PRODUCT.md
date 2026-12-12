# Quiet Theme

Status: prototype; no production release or measured competitive advantage.

## Implemented slice (experimental, commercial HOLD)
User-started presentation session reads observed HKCU personalization light/dark values and system high-contrast state, remembers the baseline in memory, and checks for changes every three seconds while active. Shows changed/unknown settings and can explicitly open Windows Personalization settings. No changes to registry, accessibility, theme, system policy or application state; no forced restoration, background service, location or schedule.

## Pending
Commercial HOLD remains: validate actual presenter pain against Auto Dark Mode and PowerToys before implementing any theme mutation/scheduling. Registry observations are not a complete public theme contract and may not represent individual app appearance. Automatic prevention, scheduling and restoration are not implemented.

## Evidence gate
See [V2 brief](../../docs/products/briefs/19-theme-schedule.md). Test source does not prove execution. Qualify Windows build, real integration and accessibility, both AOT architectures, installer/signing, localization, original assets and comparative outcomes before release. No account, backend, telemetry or payment gate.
