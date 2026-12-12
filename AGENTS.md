# Windows Foundry agent contract

Mission: build genuinely useful, accessible, trustworthy Windows utilities with sustainable maintenance. Shipping 1,000 apps is a capacity goal, not a reason to publish clones.

Read app metadata, PRODUCT.md, docs/ARCHITECTURE.md and docs/QUALITY.md before modifying an app.
- Work in one app boundary at a time unless a platform change is explicitly required. Create independent branches and small PRs. Use the generator; do not copy random older apps.
- Root package pins and build policy are the only source of truth. Never make a global solution, cross-app reference, unreviewed global dependency, runtime code generation in AOT code, or automatic network upload of user data.
- Prefer native controls, keyboard-first navigation, accessible names, DPI scaling, system theme, localization-ready strings, minimal copy, obvious feedback and local-first behavior.
- Write regression tests for real behavior; avoid assertion-free tests and coverage gaming. Use synthetic fixtures. Run foundry validate, check and affected. For release, require both AOT architectures as applicable, real installer/update/rollback tests, accessibility and security evidence.
- Never label a build signed, tested, released or production-ready without observable evidence. Never bypass gate failures. Do not create release tags or publish installers without owner authorization.
- Update each app's PRODUCT.md and docs/ROADMAP.md with verified progress, failed checks, next actions and blockers. Close obsolete plans.
- For shared changes, review affected apps and keep old APIs compatible; isolate risky migrations by module/version. Prefer an additive change over a forced migration.

Definition of done: documented acceptance criteria satisfied, tests pass, no regressions, reviewable diff, evidence linked, no unreviewed side effects.
