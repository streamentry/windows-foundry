# Windows Foundry

A factory for 1,000 independently shipped, excellent Windows desktop applications. One repository, one platform contract, one solution and release lifecycle per application.

## Quick start

Install Python 3.12+, the .NET SDK in global.json, and Visual Studio with Windows application development, MSVC C++ and Windows SDK workloads on Windows.

    python tools/foundry.py validate
    python tools/foundry.py new text-counter --name "Text Counter"
    python tools/foundry.py check reference-counter
    python tools/foundry.py affected --base origin/main --head HEAD
    python tools/foundry.py publish reference-counter --rid win-x64 --version 0.1.0

Open only apps/reference-counter/ReferenceCounter.slnx. The reference app is an internal canary, not a commercial product. Never create a root solution.

## Contracts

- apps/<slug>/app.foundry.json is the canonical application manifest; the directory is the ownership boundary.
- libs/ contains small optional reusable modules. No app-to-app or shared-to-app project references.
- Native AOT is a per-executable publish profile; regular builds and tests use JIT.
- CI computes the transitive affected set, batches at most 200 shards, and reports one stable required gate. Unknown changes fail safe to all apps.
- The release tag <slug>/vX.Y.Z builds only that app's supported architectures. Release candidates remain unsigned internal artifacts until real signing/install/update verification is implemented and approved.
- No secrets, binaries, user data or generated build output in Git. No fake QA evidence or bulk store spam.

The public website, runlumi.app/windows, is a separate static Astro site in site/ (see site/README.md); it never ships inside an app.

See docs/ARCHITECTURE.md, docs/QUALITY.md, docs/RELEASE.md, docs/ROADMAP.md, and AGENTS.md. Foundation readiness is not production readiness.
