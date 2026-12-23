# Architecture

## Scale invariants
- App folders are bounded contexts. Own manifest, solution, tests, assets, product brief and independent versions.
- Project references may point inward or into libs/ only. Libraries must not refer to applications. A solution contains the exact transitive closure. No global solution, nested package pins or dynamic project references. The Python CLI validates the graph without loading MSBuild on Linux. Future custom imports must extend the graph engine before adoption.
- Central package updates are coordinated but not automatically deployed: every affected app must pass validation and canary tests. Stable APIs, additive evolution, explicit migration PRs, no mass release tags.
- AOT executables are self-contained. Unpackaged (Velopack) builds also bundle the Windows App SDK. MSIX packages, for both the Store and test flavors, use the shared Windows App Runtime framework package instead, which the Store installs and services (owner decision, 2026-12-23). `tools/foundry.py msix` fails if a package bundles the SDK or does not declare the framework. Measure startup and installed footprint rather than promise gains.
- Build and test locally in JIT. Native publish is per architecture on Windows. Build shards contain at most ceil(affected/200) apps; max-parallel 12 initially. This bounds job cardinality, not total CPU work. Root changes still require real broad checks.
- Keep release artifacts outside Git. For developer machines, sparse checkout selected app + libs + shared + tools + root policy, but run graph validation in a full checkout. Git LFS only with a documented asset budget.

## Platform layering
UI -> app core -> optional shared libraries. Core must be testable without Windows GUI. System integrations use minimal permission. Win32 hooks and tray behavior need explicit consent and UX. Store app data under LocalAppData/WindowsFoundry/<slug> (unpackaged); package identity may change data location, so migrations are a separate feature.

## Localization
User-visible text lives in each WinUI project's `Strings/<BCP-47>/Resources.resw`, with `en-US` as the source and fallback. XAML uses `x:Uid` (for example `Input.Header`, `Copy.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name`); code uses `Microsoft.Windows.ApplicationModel.Resources.ResourceLoader` and formats numbers and dates with the current culture. A Window's title, which `x:Uid` cannot set, comes from the `WindowTitle` resource. MRT Core follows the Windows display language; `FOUNDRY_UI_LANGUAGE` overrides it for QA only (`qps-ploc` is the accented, longer pseudo-locale). `foundry validate` runs `tools/foundry_l10n.py`, which fails on a missing en-US file, keys unknown to en-US, mismatched `{n}` placeholders and malformed locale folders; missing keys fall back to en-US and are reported as coverage, not errors. New apps start localized from the template; existing apps migrate one at a time.

## Scale engineering
Measure p50/p95 queue, restore, build/test, AOT publish, failure rate and cost per change. The initial PR budget target is <10 minutes p95 for one app and <45 minutes for platform changes, not yet measured. At 20, 100, 500, 1000 apps, run representative load tests. If broad PR CI exceeds budget, split shared library blast radii, introduce versioned platform rings, and distribute shards across approved runners. Never skip correctness gates for cost alone.

## Baseline
.NET SDK 10.0.405 (LTS) and Windows App SDK 2.7.0, chosen 2026-12-12. Upgrade via a dedicated PR and canary. SDK pins are intentionally exact; refresh security patches promptly.
References: https://dotnet.microsoft.com/en-us/download/dotnet/10.0 ; https://learn.microsoft.com/windows/apps/windows-app-sdk/release-channels ; https://docs.github.com/en/actions/reference/limits ; https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/
