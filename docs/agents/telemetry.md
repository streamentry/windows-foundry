# Usage statistics (telemetry)

Load this guide for anything about usage statistics, the Settings switch, new apps, release secrets, privacy text or a network claim. The owner decision is in [2026-12-19-usage-telemetry](../decisions/2026-12-19-usage-telemetry.md); the core rule is in [AGENTS.md](../../AGENTS.md).

## What is sent

Every app sends anonymous usage statistics to our own service (`https://telemetry.runlumi.app`, factory ingest `POST /v1/ingest`, AES-256-GCM envelope). Nothing else, and never through a third-party SDK.

| Sent | Example |
| --- | --- |
| App id (lowercase `appId` from `app.foundry.json`) and environment | `windowsfoundry.fileorganizer`, `production` |
| App version, Windows version, CPU architecture, UI language, how it was installed | `1.2.0`, `10.0.26100.0`, `x64`, `de-DE`, `direct` or `microsoft_store` |
| Random install id (new after opt-out and back on, or reinstall), random session id, random event id | UUID v4 |
| Event name and time | `first_open`, `session_start`, `session_end`, `active_day`, `telemetry_queue_loss` |
| Allowlisted properties | `session_end.duration_seconds`, `telemetry_queue_loss.dropped_count` |
| Country, derived by the service from the connection | `DE`; the IP address and user agent are not stored, and the install id is stored only hashed |

Never sent: file names, paths or contents, typed, dictated or recognized text, clipboard data, window titles, process or host names, URLs, settings values, user or account names, hardware or advertising ids. Data for one install id can be deleted on request through the service's admin `POST /v1/delete-install`; never ask users to send the id through support logs. Apps may add coarse events only with `TelemetryPolicy.Allow` and only enumerated values (for example `feature_used` with `feature` one of `export`, `undo`); never free text.

## How an app is wired

`foundry.py new` does all of this; `foundry.py validate` fails when any part is missing.

1. The entry project references `libs/Foundry.Telemetry/Foundry.Telemetry.csproj`, and the app `.slnx` lists it and `libs/Foundry.Storage`.
2. `App.OnLaunched` calls `Foundry.UsageStatistics.Start("<lowercase appId>", "<slug>")` before creating the window and `window.Closed += (_, _) => Foundry.UsageStatistics.Stop();`. `shared/UsageStatistics.cs` is compiled into every WinUI app.
3. The main window has a Settings button (gear) whose flyout holds a `ToggleSwitch x:Name="ShareUsageToggle"` with the header "Share anonymous usage statistics", the note "Sends anonymous usage statistics (app opens, session length) to our own server. Not linked to you, not used for tracking, and never includes your files, text or other content." and a "Privacy policy" link to `https://runlumi.app/windows/privacy/`. Localized apps use `x:Uid` and carry the strings in every locale ([localization](localization.md)); the code calls `Foundry.UsageStatistics.Bind(ShareUsageToggle)` after `InitializeComponent()`.
4. The MSIX manifest template declares `<Capability Name="internetClient" />`.

Behavior: on by default from the first launch, no prompt. Turning the switch off deletes the queue and the install id, cancels a send in flight and is remembered. Turning it on again starts a new install id. A build without telemetry configuration disables the switch and stores and sends nothing. Data lives in `%LOCALAPPDATA%\WindowsFoundry\<slug>\telemetry\<environment>\`. The queue holds at most 500 events, 256 KiB and 7 days; sends retry with backoff and never block the UI.

## Build configuration and secrets

Directory.Build.targets reads these MSBuild properties (in CI from environment variables, never command-line arguments, never printed) and embeds them as assembly metadata in the app exe:

| Property | CI source | Format |
| --- | --- | --- |
| `FoundryTelemetryEndpoint` | secret `TELEMETRY_ENDPOINT` | https origin, for example `https://telemetry.runlumi.app`, or that origin plus `/v1/ingest` |
| `FoundryTelemetryKey` | secret `TELEMETRY_KEY` | the 32-byte ingest key as unpadded base64url (43 characters) |
| `FoundryTelemetryKid` | secret `TELEMETRY_KID` | key id, 1-32 of `A-Z a-z 0-9 - _`; default `v1` |
| `FoundryTelemetryEnvironment` | workflow | `production` for release candidates and Store packages; default `development` |
| `FoundryTelemetryDistribution` | workflow | `direct` (default) or `microsoft_store` |

Endpoint and key must be set together; a malformed value fails the build with a message that names the property, not the value. Only `release-dispatcher.yml` (through `_build-winui-app.yml`) and the store flavor of `msix-package.yml` pass the secrets, and only to the publish or package step. Pull-request, check, test-flavor and UI-capture builds get none.

The key is an ingest key, not a secret that protects data: anyone can extract it from a shipped exe. The service limits what it accepts (allowlisted app ids, rate limits, 100 new app/environment pairs per day, 1000 in total). Rotate it by adding a new key id on the service and changing `TELEMETRY_KEY` and `TELEMETRY_KID`. Never commit a key; tests use the public test key in `libs/Foundry.Telemetry.Tests/vector.json`.

Each app is one app id; with `production` from release builds and `development` from any other configured build, the repository uses at most two app/environment pairs per app.

## Text that must match

- Product docs, the website and Store text must not say "no telemetry", "no network" or "nothing leaves this PC". Say instead what stays local (files, text, recordings) and that anonymous usage statistics are sent and can be turned off in Settings.
- Keep the true promises: no ads, no required account, no upload of your files or content, works offline.
- The website privacy page (`site/src/pages/privacy.astro`) describes exactly the table above; change it with this guide.
- Microsoft Store: in Partner Center declare that the app collects usage data (product usage, not linked to identity, not used for tracking), link the privacy policy URL, and keep the `internetClient` capability. See [store-listing](store-listing.md) and [RELEASE](../RELEASE.md).
