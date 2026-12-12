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
