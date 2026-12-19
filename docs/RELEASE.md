# Release protocol

Tag format: <slug>/vX.Y.Z. Each app has immutable identity and its own version history. Tag dispatcher produces unsigned Native AOT release candidates for the manifest architectures, using reusable build workflow; artifacts have limited retention. This is NOT public distribution. No tag is created automatically.

Production release is disabled by default and must fail closed. Before enabling:
1. Provision Azure Artifact Signing account/profile and narrowly scoped workload identity federation in a protected release environment. Verify organization/identity eligibility. Do not store signing credentials in repo.
2. Integrate Velopack early startup/lifecycle and pin matching vpk and runtime versions. Download previous per-app/per-RID feed before packing to produce deltas. Sign app-owned binaries and final installer using Azure; verify Authenticode. No unsigned fallback. Use separate channels per RID and per app, never replace an existing version.
3. Test install/uninstall, N-1 upgrade, interrupted update, offline recovery and rollback on real Windows x64 and ARM64. Generate SHA-256 manifest, SBOM and provenance. Sign/verify package and test installed artifact, not just build output.
4. Release builds get the usage-statistics secrets `TELEMETRY_ENDPOINT`, `TELEMETRY_KEY` and `TELEMETRY_KID` in the publish step only ([telemetry](agents/telemetry.md)); a candidate built without them sends nothing and must not be published. Publish immutable assets first to GitHub Releases or R2 and feed index last, after verification. Use an explicit protected environment approval, per-app concurrency and no release from unreviewed commits.
5. WinGet PR only after public stable URL, hashes, installer behavior and manifests validated. Scope token to required repository or use a dedicated bot. Never auto-merge third-party PRs.
6. MSIX is a separate distribution adapter with separate identity, manifest/cert, Store policies and update path; do not use Velopack inside a Store/MSIX app unless proven supported.

Read: https://docs.velopack.io/ ; https://github.com/Azure/artifact-signing-action ; https://github.com/microsoft/winget-pkgs .

Blockers are deliberate: no cloud account, signing profile, public release endpoint, installer runtime or installation evidence was supplied. Do not remove fail-closed production flag as a substitute.

## Microsoft Store path (MSIX)

Store submission is a separate distribution adapter. Do not submit Velopack artifacts or reuse the direct-release signing workflow for the Store path. Microsoft signs MSIX packages after certification; a CA-trusted publisher certificate is not required for Store submission. The app package still has to carry the exact identity assigned to the reserved Partner Center app.

### Partner Center account setup

The owner selected a Company developer account on 2026-12-18; enrollment and verification are still pending. Follow [docs/STORE_ACCOUNT_SETUP.md](STORE_ACCOUNT_SETUP.md) for the current Microsoft onboarding steps and the exact identity values needed by the Store packager. Account creation, business verification and agreement acceptance require the owner.

### Inventory checked 2026-12-18

- Track all 19 executable projects individually in [the Store release tracker](STORE_RELEASE_TRACKER.md); it currently records 0 published listings and includes the internal canary and commercial HOLD explicitly.
- The repository has 19 executable app projects: 18 are marked `prototype`; `reference-counter` is marked `internal`.
- All 19 manifests currently select only `velopack`. The MSIX adapter has a shared manifest template, but no app-specific `Package.appxmanifest`, Partner Center identity or Store product ID is present.
- Eighteen apps now have package logo files in `apps/<slug>/store/assets`; all 72 PNGs match the MSIX adapter's required dimensions. `theme-schedule` remains on commercial HOLD without package art. These logos do not constitute a completed Store listing or screenshot set.
- The WinUI entry projects set `WindowsPackageType=None`.
- `file-organizer` is the first product candidate to qualify, not a release-ready app. Its product and recovery evidence remains incomplete. `theme-schedule` is on commercial HOLD; `reference-counter` is an internal canary. Neither is eligible for a public listing while those statuses remain in force.

### MSIX adapter (account-independent)

`python tools/foundry.py msix <slug> --rid <rid> --version X.Y.Z --flavor test|store [--jit]` renders `templates/msix/Package.appxmanifest.tpl` and logo assets into `artifacts/<slug>/<version>/msix-<flavor>/<rid>/stage`, then runs single-project MSIX packaging through `Directory.Build.targets` (inert unless `FoundryMsixStage` is set). Packages are never signed by the tool.

- `test` flavor: identity `WindowsFoundry.LocalTest.<Pascal>`, publisher `CN=Windows Foundry Local Test` (sign with `tools/msix-test-cert.ps1`; smoke-test with `tools/msix-smoke.ps1`), generated grey placeholder logos and `SideloadOnly` mode. This identity is not uploadable to the Store. `--jit` (test only) skips Native AOT where the MSVC linker is absent.
- `store` flavor: requires app status `beta`/`ready`, `msix` in the manifest packaging list, `apps/<slug>/store/identity.json` (`identityName`, `publisher`, `publisherDisplayName`, `storeProductId`, copied from Partner Center) and original PNGs in `apps/<slug>/store/assets` at the sizes listed in `tools/foundry_msix.py`. Native AOT and `StoreUpload` mode are enforced. Any missing input fails closed.
- `.github/workflows/msix-package.yml` builds Native AOT packages for win-x64 and win-arm64 on `windows-2025` and uploads them with SHA-256 sums (14-day retention, not distribution).

Evidence 2026-12-15 (developer PC, Windows 11 Pro 26200, x64, .NET SDK 10.0.405):
- `foundry.py validate` passes for 19 apps. Tool unit tests: 14 pass, including 5 new MSIX tests.
- `foundry.py check reference-counter` built with 0 warnings and passed 8/8 tests.
- The `--flavor test` x64 Native AOT build FAILED locally: "Platform linker not found" (no Visual Studio C++ tools on this PC). CI AOT packaging for PR #16 head `84f2218` is verified below.
- The `--flavor test --jit` x64 build produced `ReferenceCounter.App_0.1.0.0_x64.msix` (96,466,099 bytes, SHA-256 `2E5245AAFA4F6E47E2E6239A6B0293559DE581F3D0E0714E019E1C1EC76881EA`). The build warned that `mspdbcmf.exe` is missing, so no symbols package was produced.
- `Add-AppxPackage -AllowUnsigned` FAILED with 0x80073D2B: an unsigned package cannot include Executable activations. The test flavor therefore uses publisher `CN=Windows Foundry Local Test`, signed by `tools/msix-test-cert.ps1`. The owner approved trusting that certificate (thumbprint `1B33470A09BF675AE2A5E8473A656385965ED67D`, expires 2027-06-15) in LocalMachine\TrustedPeople. Remove it with `-Action Remove`.
- `tools/msix-smoke.ps1` PASSED with x64 JIT test packages v0.1.0.0 (signed SHA-256 `2977DB3A…0AC6`) and v0.1.1.0 (`0073F2D1…FACBE`). Steps: valid signatures; install; launch (window "Reference Counter" from `C:\Program Files\WindowsApps\…`) and still responding after 2 s; in-place update 0.1.0.0 → 0.1.1.0 within package family `WindowsFoundry.LocalTest.ReferenceCounter_kg29vda0cvs3c`; relaunch; uninstall. Scope: packaging lifecycle only. No UI workflow, accessibility, data-migration (the canary stores no data), offline or ARM64 install testing was done.
- MSIX CI run [50116897452](https://github.com/streamentry/windows-foundry/actions/runs/50116897452) (`msix-package.yml`, PR #16 head `84f2218`) PASSED on windows-2025 after the Port Doctor mainline merge. Native AOT test-flavor packages were built for win-x64 and win-arm64; the uploaded artifact archives were 51,924,730 and 51,146,316 bytes respectively. Build evidence only: neither AOT package has been installed or launched.
- Foundry CI run [50116897458](https://github.com/streamentry/windows-foundry/actions/runs/50116897458) (PR #16 head `84f2218`) PASSED all 21 jobs: validation/tool checks, all 19 app build/test shards, and the required aggregate.

### Qualification sequence

1. Reserve each product name in Partner Center. Record the package identity `Name`, `Publisher` and `PublisherDisplayName` from that account, plus the Store product ID, in non-secret app metadata. Never guess these values from `appId` or a GitHub owner name. Keep API credentials in protected CI settings, not in Git.
2. Add a Store package manifest and original, licensed package artwork for one qualified app. Build a Store submission package for every supported architecture. Microsoft documents `.msixupload` as the preferred upload when the packaging tool generates it; separate architecture `.msix` files are also supported. Single-project MSIX currently emits one architecture at a time, so qualify either per-architecture packages or a packaging project that creates the upload bundle before selecting the shared adapter.
3. On real Windows x64 and ARM64 machines, install the packaged build, launch its full workflow, update it over the previous package identity, verify local-data handling, and uninstall it. Add migration checks where the app has existing user data. Run the required accessibility, privacy, security and app-specific failure tests. A successful compile is not package-install evidence.
4. Complete the Store listing for that app: description, categories, age rating, markets, pricing, required support or privacy links, original screenshots and icon. Do not use generated placeholders as customer-facing artwork.
5. Submit one app at a time through Partner Center. Record the package hash, submission ID, certification outcome and public listing URL. Start the next app only after the canary is certified and its Store-installed update path is verified.

Current references: [single-project MSIX](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/single-project-msix), [WinUI CI packaging](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/ci-for-winui3), [MSIX package requirements](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements), [Store package identity](https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details).
