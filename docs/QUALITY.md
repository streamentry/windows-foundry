# Quality gates

Every product must solve a distinct user job. Do not release thin clones or count placeholders as apps.

| Gate | Evidence | Initial target |
| --- | --- | --- |
| Product | User job, alternatives, acceptance tests, support owner | documented |
| Build | Clean restore/build, no warnings, all tests | required PR |
| Correctness | Critical-path tests, failure cases, regression tests | 90%+ core branch coverage target; report actual |
| Mutation | Selected high-risk core logic | 80%+ mutation score target |
| AOT | x64 and ARM64 native publish, launch check on matching hardware (`foundry.py publish` runs it), no unresolved trim/AOT warnings | every candidate |
| UX | Keyboard-only, Narrator, high contrast, 100–200% DPI, light/dark, text expansion (run with `FOUNDRY_UI_LANGUAGE=qps-ploc`), localization (all text in `Strings/*/Resources.resw`; `foundry validate` checks keys and placeholders) | documented real run |
| Reliability | Startup, crash recovery, disk-full, corrupt data, no network | app-specific evidence |
| Performance | Cold start p95, idle CPU, working set, installer size | establish baseline, prevent regressions |
| Privacy | No account; no network by default except anonymous usage statistics ([telemetry](agents/telemetry.md), Settings switch); explicit opt-in for anything else; no secret or PII logs | required |
| Security | Dependency audit, threat model, signature, least privilege | required |
| Distribution | Install/uninstall, N-1 upgrade, rollback, offline, clean VM, Windows 11 and ARM64 | real evidence |
| Design | App DESIGN.md followed, its acceptance checks run on the real UI | documented real run |
| Assets | Original icon, correct screenshots, locale/store copy, licenses | required |

The current automatic gates are graph validation, CLI tests, app build/tests and release-candidate publish. Coverage instrumentation, mutation testing, actual GUI automation (FlaUI/UI Automation), performance benchmarks, package signing, install/update and policy enforcement are pending. Do not claim these targets are enforced until CI actually enforces them. Use a real Windows VM with interactive session for GUI automation; a passing build is not a launch test.
