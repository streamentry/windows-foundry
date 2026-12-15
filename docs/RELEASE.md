# Release protocol

Tag format: <slug>/vX.Y.Z. Each app has immutable identity and its own version history. Tag dispatcher produces unsigned Native AOT release candidates for the manifest architectures, using reusable build workflow; artifacts have limited retention. This is NOT public distribution. No tag is created automatically.

Production release is disabled by default and must fail closed. Before enabling:
1. Provision Azure Artifact Signing account/profile and narrowly scoped workload identity federation in a protected release environment. Verify organization/identity eligibility. Do not store signing credentials in repo.
2. Integrate Velopack early startup/lifecycle and pin matching vpk and runtime versions. Download previous per-app/per-RID feed before packing to produce deltas. Sign app-owned binaries and final installer using Azure; verify Authenticode. No unsigned fallback. Use separate channels per RID and per app, never replace an existing version.
3. Test install/uninstall, N-1 upgrade, interrupted update, offline recovery and rollback on real Windows x64 and ARM64. Generate SHA-256 manifest, SBOM and provenance. Sign/verify package and test installed artifact, not just build output.
4. Publish immutable assets first to GitHub Releases or R2 and feed index last, after verification. Use an explicit protected environment approval, per-app concurrency and no release from unreviewed commits.
5. WinGet PR only after public stable URL, hashes, installer behavior and manifests validated. Scope token to required repository or use a dedicated bot. Never auto-merge third-party PRs.
6. MSIX is a separate distribution adapter with separate identity, manifest/cert, Store policies and update path; do not use Velopack inside a Store/MSIX app unless proven supported.

Read: https://docs.velopack.io/ ; https://github.com/Azure/artifact-signing-action ; https://github.com/microsoft/winget-pkgs .

Blockers are deliberate: no cloud account, signing profile, public release endpoint, installer runtime or installation evidence was supplied. Do not remove fail-closed production flag as a substitute.

## Microsoft Store path (MSIX)

Store submission is a separate distribution adapter. Do not submit Velopack artifacts or reuse the direct-release signing workflow for the Store path. Microsoft signs MSIX packages after certification; a CA-trusted publisher certificate is not required for Store submission. The app package still has to carry the exact identity assigned to the reserved Partner Center app.

### Inventory checked 2026-12-15

- The repository has 19 executable app projects: 18 are marked `prototype`; `reference-counter` is marked `internal`.
- All 19 manifests currently select only `velopack`. No app has a `Package.appxmanifest` or Store artwork in its `assets` directory.
- The WinUI entry projects set `WindowsPackageType=None`. There are no Partner Center product IDs or Store package identities in the repository.
- `file-organizer` is the first product candidate to qualify, not a release-ready app. Its product and recovery evidence remains incomplete. `theme-schedule` is on commercial HOLD; `reference-counter` is an internal canary. Neither is eligible for a public listing while those statuses remain in force.

### Qualification sequence

1. Reserve each product name in Partner Center. Record the package identity `Name`, `Publisher` and `PublisherDisplayName` from that account, plus the Store product ID, in non-secret app metadata. Never guess these values from `appId` or a GitHub owner name. Keep API credentials in protected CI settings, not in Git.
2. Add a Store package manifest and original, licensed package artwork for one qualified app. Build a Store submission package for every supported architecture. Microsoft documents `.msixupload` as the preferred upload when the packaging tool generates it; separate architecture `.msix` files are also supported. Single-project MSIX currently emits one architecture at a time, so qualify either per-architecture packages or a packaging project that creates the upload bundle before selecting the shared adapter.
3. On real Windows x64 and ARM64 machines, install the packaged build, launch its full workflow, update it over the previous package identity, verify local-data handling, and uninstall it. Add migration checks where the app has existing user data. Run the required accessibility, privacy, security and app-specific failure tests. A successful compile is not package-install evidence.
4. Complete the Store listing for that app: description, categories, age rating, markets, pricing, required support or privacy links, original screenshots and icon. Do not use generated placeholders as customer-facing artwork.
5. Submit one app at a time through Partner Center. Record the package hash, submission ID, certification outcome and public listing URL. Start the next app only after the canary is certified and its Store-installed update path is verified.

Current references: [single-project MSIX](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/single-project-msix), [WinUI CI packaging](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/ci-for-winui3), [MSIX package requirements](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements), [Store package identity](https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details).
