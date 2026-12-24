# Intentional Focus

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. No measured competitive advantage.

## Implemented slice
Voluntary focus session with explicit next action, monotonic countdown, pause/resume and end. Local session only; no app blocking, surveillance or punishment. Only anonymous usage statistics are sent (on by default, off in Settings); they never include session content. Expiry prompts the user to choose the next action. No automatic recurring schedules or claim of productivity/mental-health benefit.

## Pending
Real-user crossover pilot (the brief's gate), incumbent comparison, localization of the new strings.

## Evidence gate
See [V2 brief](../../docs/products/briefs/11-focus-blocker.md). Unit-test source is not execution evidence. Qualify actual Windows build, launch, accessibility, both architecture AOT publishes, installer/signing, localization, original assets and comparative task results before promotion. No account, backend, telemetry or payment gate.

## Intention checkpoint (2026-12-17)
The brief's core workflow is now built. Before a session, the user can list apps that ask them to check in. They type process names or use **Open apps** then **Add app**. The list is optional and voluntary.

**During a running session**, switching to a listed app brings this window to the front, above the app. It shows "You planned to" and the user's own next action, with two choices:
- **Back to it** returns to the window the user was in before the switch.
- **Stay 5 minutes** closes the checkpoint, and nothing asks again for 5 minutes. There is no lockout, no blocking and no countdown to wait out.

**Rules** (`CheckpointPolicy`, 7 unit tests):
- Only during a running session (not paused), and only for listed apps.
- Once per entry into a listed app: moving between its windows, or ignoring the checkpoint, asks nothing new.
- Switches to this app itself are ignored.

**What is read:** only the process name of the foreground window, through `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)`, and only while a session with listed apps runs. Window contents, titles and keystrokes are never read. The counts (checkpoints, went back, stayed) are kept in memory, shown when the session ends, and never saved or sent.

**Checked through the real window** (`tests/FocusBlocker.Tests/Fixtures/checkpoint-drive.ps1`):
- Setup: Character Map (`charmap.exe`, built into Windows) as the listed app, and a synthetic "WF Task" window as the task. Real mouse clicks on the app's buttons.
- Result: **10/10 checks passed in 3 of 3 runs.**
  - Checkpoint shown 8–37 ms after Character Map's window appeared.
  - Back to it put the task window in front again, and the window left always-on-top.
  - Stay silenced the next switch.
  - A switch to an unlisted app asked nothing.
  - The counts at the end were 2 / 1 / 1.
  - No unnamed buttons, edits or combo boxes.

**Limits:**
- **No pilot**: the gate is a 7-day counterbalanced pilot with 10 consenting adults. Whether the checkpoint reduces unwanted switches is **unknown**.
- Windows can refuse to give focus back. If that happens, the status says to use Alt+Tab rather than claiming success.
- Apps are matched by process name, so every window of a browser counts as the browser. Sites are not distinguished.
- The new strings are not localized. The checkpoint was not checked at 200 % text size.

## Cold Turkey Blocker Free 4.9.2 on the same task (2026-12-17)
Installed with winget (`ColdTurkey.Blocker.Free`, from getcoldturkey.com; the installer needs administrator rights) and tried through its own window. The task was the one above: ask the user to check in when they switch to Character Map during focus time.

**The free version cannot do this task:**
- The block's **Apps** tab shows "this feature is reserved for pro users". App blocking is paid.
- Every break type that could act as a gentle checkpoint is paid as well: Pomodoro shows the same pro message, and Delay did not respond to clicks. Free blocks allow only "No breaks", which is a hard block for the whole duration.
- The free version's own action is blocking **websites**. On first start it asks to install extensions into every browser, and it force-closes browsers whose extension is disabled during a locked block. The extensions were not installed for this run, to leave the owner's browsers unchanged.

**Reading:**
- For this workflow (an app, a gentle check-in, an always-available way to stay), Intentional Focus does for free what Cold Turkey Blocker Free cannot do at all.
- Cold Turkey **Pro** (paid) has app blocking and Delay/Allowance breaks. It was not bought or tested, so this is **not** a comparison with Cold Turkey's best configuration.
- Its approach is enforcement (hard blocks, locks, administrator service), which the brief records as serving a different preference.
- This is a capability check, not the brief's gate (a 7-day pilot, 20 % fewer self-reported unwanted switches). Whether the checkpoint reduces switching is still **unknown**.

Left on the owner's PC: Cold Turkey Blocker Free 4.9.2 installed (machine-wide, with its service). No block was turned on or saved, and no browser extension was installed. The owner chose to keep it installed.

