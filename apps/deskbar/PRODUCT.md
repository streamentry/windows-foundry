# QuietBar Travel

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. Event-driven updates are implemented and its own CPU cost is measured below against the previous build; YASB has not been run.

## Implemented slice
A native window showing local clock, battery charge/power status, connection state, physical memory load and CPU utilization calculated from successive Windows GetSystemTimes snapshots. User may pause updates; the widgets make no network requests, and the only traffic is anonymous usage statistics (off in Settings). Updates are event-driven (see below); no taskbar injection, scripts, system setting changes or external dependency.

## Pending
Compact always-on-top/appbar behavior, per-monitor/fullscreen handling, microphone-in-use state, accessible visual customization, multi-processor-group qualification, resource/energy benchmark. CPU display is a sampled estimate for the processor group covered by the API, not an all-machine guarantee.

## Evidence gate
See [V2 brief](../../docs/products/briefs/02-deskbar.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.

## Event-driven updates and measured cost (2026-12-16)
**What changed:**
- **Clock:** shows minutes and wakes once, at the start of the next minute.
- **Battery, energy saver and connection:** update on Windows events (`PowerManager`, `NetworkInformation`), not by polling.
- **CPU and memory:** sampled only while the window is visible and not minimized: every 3 s, 5 s on battery, 15 s in energy saver.
- **Budget line:** shows each widget's update count and the bar's own CPU time.
- **Bars:** CPU and memory bars are static shapes. The value is in the text beside them, so screen readers lose nothing.

**Measured** with `tests/Deskbar.Tests/Fixtures/measure-cpu.ps1`: the previous build and this one run side by side on the same PC (Windows 11, AC power, no battery), with 30 s warm-up, then 5 min visible and 5 min minimized. The figures are process CPU time.

| Build | Visible (ms of CPU per minute) | Minimized | 
|---|---|---|
| Previous (2 s polling, seconds clock, ProgressBar) | 1,547 (first run: 2,112) | 1,166 (first run: 431) |
| This build | **112** | **25** |
| Reduction | **93 %** | **98 %** |

**What the measurement found:**
- **The progress bars were the cost.** Making updates event-driven alone cut visible cost by only 28 % (2,112 → 1,528 ms/min). Splitting the cost showed the clock costs 16 ms/min, while CPU and memory updates cost 1,516 ms/min, and 141 ms/min without updating the two WinUI `ProgressBar`s. Each value change animates, so the animated bars were about 90 % of the bar's cost. They are now static.
- **Accessible names hid content.** The clock and budget text had fixed names ("Time"), which hid their content from screen readers. They were removed. UIA check: 0 unnamed buttons, bars or text.

**Limits:**
- **YASB not compared.** YASB 2.0.9 (the brief's incumbent) has only a machine-wide MSI (winget reports no per-user installer). The install on 2026-12-16 stalled at the administrator prompt, and the owner chose to skip YASB for now. The brief's gate (≥30 % lower CPU or energy than configured YASB over 8 h battery and AC traces) is **not** shown. This table compares against our own previous build only.
- **Short runs, no energy data.** The previous build's numbers varied between runs; these are 5-minute runs on AC, not 8-hour traces or energy readings.
- **Not yet built:** microphone state, appbar/always-on-top behaviour, and per-monitor layouts.
- No timed setup tasks with users. New strings are not localized.

## Compared with TrafficMonitor 1.86 Lite (2026-12-17)
YASB was skipped (above), so the market comparison uses TrafficMonitor 1.86, a widely used lightweight Windows status window. Its portable x64 "Lite" build from its GitHub releases needs no installer or administrator, and leaves out the hardware-monitor driver. It ran with default settings: CPU, memory and network speed, updated every 1 s.

**The run:** `Fixtures/measure-cpu.ps1`, both bars side by side on the same PC (Windows 11, AC power), with 30 s warm-up, then 5 min visible and 5 min minimized. The figures are process CPU time; one run.

| | QuietBar | TrafficMonitor 1.86 Lite (defaults) |
|---|---|---|
| Visible, ms of CPU per minute | **184** | 538 (QuietBar 66 % lower) |
| Minimized, ms of CPU per minute | **3** | 394 (QuietBar 99 % lower) |
| Working set | 149 MB | **46 MB** (QuietBar about 3× more) |

**Reading:**
- **CPU:** QuietBar clears the brief's ≥30 % lower-CPU bar against this incumbent on AC, visible and minimized.
- **Memory is a real trade-off:** the WinUI runtime makes QuietBar's working set about three times TrafficMonitor's native (MFC) window. This is recorded against the "not clearly worse outside the core job" rule.
- **The defaults differ:** TrafficMonitor updates every 1 s, and its main window shows only network speed unless "show CPU and memory" is turned on. QuietBar samples CPU every 3 s on AC. A matched run follows.
- **The widgets are not identical:** TrafficMonitor shows network speed, and QuietBar shows clock, battery and connection state.

**Matched run:** TrafficMonitor `monitor_time_span = 3000`, CPU and memory shown, update check off.

| | QuietBar | TrafficMonitor 1.86 Lite (3 s, CPU and memory shown) |
|---|---|---|
| Visible, ms of CPU per minute | **106** | 253 (QuietBar 58 % lower) |
| Minimized, ms of CPU per minute | **12.5** | 259 (QuietBar 95 % lower) |
| Working set | 139 MB | **31 MB** (QuietBar about 4.5× more) |

Across both runs QuietBar stays at least 58 % lower on CPU and at least 3× higher on memory.

**Where the memory goes** (JIT Release build, 45 s after start):

| | QuietBar | TrafficMonitor |
|---|---|---|
| Working set | 134 MB | 31 MB |
| Private memory | 70 MB | 9 MB |
| Loaded modules | 132 | 71 |

QuietBar's largest modules:
- **The Intel GPU shader compiler, `igc64.dll`, 83 MB mapped.** WinUI draws through Direct3D composition, so the GPU driver loads even for a small text window.
- **.NET in this JIT build:** the Windows SDK projection (24 MB), CoreLib (15 MB) and WinUI XAML (14.5 + 7 MB).

**Native AOT build (2026-12-17):** built locally after Visual Studio Build Tools 2026 (C++) was installed. Same matched TrafficMonitor settings; one run.

| | QuietBar (AOT) | TrafficMonitor 1.86 Lite (3 s) |
|---|---|---|
| Visible, ms of CPU per minute | **72** | 159 (QuietBar 55 % lower) |
| Minimized, ms of CPU per minute | **9.4** | 234 (QuietBar 96 % lower) |
| Working set | 109-110 MB | **36-37 MB** |
| Private memory | 70 MB | **9 MB** |

**Effect of AOT on memory:**
- AOT cut the working set from 134 to 109 MB and loaded modules from 132 to 105.
- Private memory did not change (70 MB).
- The GPU stack that WinUI composition loads is still the largest item: `igc64.dll` maps 83 MB.

**Conclusion:**
- The memory gap (about 3× working set, about 8× private) is structural to WinUI. It is accepted as a trade-off outside the core job (low CPU and energy).
- Closing it would need a non-WinUI renderer, which the brief does not justify.

**Memory settings tried (2026-12-17), negative result.** Native AOT win-x64 builds, three alternating runs each, 45 s after start and 30 s after minimizing:

| Build | Working set, visible / minimized | Private memory |
|---|---|---|
| Current AOT build | 109 / 108-109 MB | 69-70 MB |
| Same plus non-concurrent GC, `UseSystemResourceKeys`, `IlcOptimizationPreference=Size` | 109 / 108-109 MB | 69 MB |

No measurable change, and minimizing does not release memory either. Our code and the .NET runtime settings are not where the memory is; it is the WinUI XAML and GPU composition stack. Trimming the working set artificially (for example `EmptyWorkingSet`) was rejected: it moves pages to standby without using less memory. Closing the gap would need a different renderer (for example plain Win32 controls), which changes the app's UI stack and design and needs an owner decision.

**Release blocker found: the AOT publish output crashes at launch.**
- `foundry.py publish` (the CI release path) runs `dotnet publish -p:PublishAot=true -o <dir>`. That output leaves out the app's own `Deskbar.App.pri`, `App.xbf` and `MainWindow.xbf`.
- Started from that folder, the exe crashes in `Microsoft.UI.Xaml.dll` (0xC000027B).
- Copying the three files from the `win-x64` build folder fixes it. The measurement above used that fix.
- `foundry.py publish` only checks that an exe exists, so CI would not catch this.
- This is a platform issue for every WinUI app, to be fixed in its own change.

**Not shown:**
- 8-hour battery and AC energy traces;
- missed-state checks;
- the 5-user, 60-second layout task.

The gate is therefore still not fully met.

## Win32 renderer experiment (2026-12-18)
The owner asked to try closing the memory gap with a different UI stack. `src/Deskbar.Win32` is the same status window on plain Win32 `STATIC` and `BUTTON` controls, Native AOT, with no WinUI and no WinRT. It reuses `Deskbar.Core` unchanged and keeps the same behaviour:
- clock once a minute;
- battery and battery saver from `WM_POWERBROADCAST` and a power-setting notification;
- connection from `NotifyNetworkConnectivityHintChange`, with Wi-Fi, wired or mobile taken from the active adapter;
- CPU and memory sampled only while visible and not minimized (3 s on AC, 5 s on battery, 15 s with battery saver);
- the same text, the update-cost line, and Pause/Resume.

The bars are painted and carry no information of their own. The WinUI app is still the entry project; this is an experiment, not a replacement.

**Memory and CPU** (Native AOT x64 builds; TrafficMonitor 1.86 Lite with the matched settings: 3 s, CPU and memory shown, update check off). Two alternating runs each. Memory is read 45 s after start and again after minimizing; CPU is measured over 2 minutes visible and 1 minute minimized.

| | Win32 experiment | WinUI app (AOT) | TrafficMonitor 1.86 Lite |
|---|---|---|---|
| Working set | **21 MB** | 109 MB | 36-38 MB |
| Private memory | **5 MB** | 69 MB | 10 MB |
| CPU, visible (ms/min) | 31, 78 | 16, 78 | 578, 141 |
| CPU, minimized (ms/min) | 0, 0 | 16, 0 | 375, 344 |

- The Win32 window uses about 43 % less working set and half the private memory of TrafficMonitor, and about a fifth of the WinUI build's.
- Our builds' visible CPU figures are near the 15.6 ms timer resolution of the process CPU counter, so the two runs differ widely; both stay well below TrafficMonitor's. Minimized, the Win32 window used no measurable CPU.
- Executable: 1.7 MB, one file.

**Checked.**
- Through MSAA (the layer screen readers use for classic controls), every label is static text (role 41) and the button is a push button (role 43), all with the right names.
- PowerShell's managed UI Automation client showed every control as a "Pane"; it could not load its proxies for classic controls. Narrator itself was not run.
- Keyboard: the button has focus at start; Space and Enter pause and resume it.
- Minimizing puts sampling to sleep ("Hidden; CPU and memory sampling is asleep."), and restoring resumes it.
- Rendered correctly at 150 % (144 DPI) in the light theme: wrapped text, accent-coloured bars, and the status beside the button.
- `foundry check deskbar`: 19/19 tests. The 10 new tests cover DPI scaling of the layout, bar clamping, system colours in high contrast, and text contrast of at least 7:1 in both themes.

**Not checked or missing.**
- Dark mode and high contrast were not viewed on screen; checking them means switching the owner's Windows theme.
- The status line is not announced as a live region, as the WinUI version does.
- ARM64 was not built. There is no installer.
- Strings are still inline, as in the WinUI app; there is no localization.
- No DESIGN.md exists on this branch. Adopting the Win32 window as the product would change the UI stack and needs a design review and an owner decision.

