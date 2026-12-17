# Bug Report Capsule

Status: prototype; no signed installer, release approval or competitive benchmark. Window capture with verified solid-black redaction and an offline bundle is implemented and tested below; ScreenToGif has not been compared.

## Implemented slice
Compose a structured bug reproduction report with title, exact steps, expected and actual behavior and optional sanitized environment text. Preview Markdown locally and copy on explicit click. No capture, no keystroke monitoring, no automatic environment harvesting or network. This slice does not claim redaction: user must omit sensitive data. No binary attachment or ZIP generation yet.

## Pending
Explicit window capture, trim, mask and verify exported frames, approved attachments, ZIP bundle, real reproduction tests and ticket templates.

## Evidence and release gate
See [V2 product brief](../../docs/products/briefs/17-screen-clip.md). This is a bounded working slice, not the full V2 specification. Windows builds, launch, AOT, accessibility, real fixtures, localization, original assets, installer/signing and actual competitive/user evidence must be recorded before promotion. No account, backend, default telemetry, entitlement or release.

## Window capture with verified redaction (2026-12-16)
1. **List windows**, choose one, then **Capture window**. The app captures that window once, with `PrintWindow` (`PW_RENDERFULLCONTENT`) at its real pixel size: the capture runs per-monitor DPI-aware, so it is never shrunk. Nothing is recorded in the background, and no keystrokes are captured.
2. Under **Areas to hide**, enter `x, y, width, height` per line, in the captured pixels shown. The areas are painted **solid opaque black**. Blur and pixelation are deliberately not used, because both leave recoverable information.
3. **Save redacted bundle** encodes the PNG, then **decodes it again** and checks that every hidden pixel is black. Only if 0 pixels leaked does it write `bug-report-xxxxxxxx.zip` to the folder you give, never overwriting a file. The bundle holds `report.md` (the existing Markdown report plus an image link) and `screenshot.png`. Its entries carry a fixed 2000-01-01 time, so the capture time isn't revealed.

**Seeded test through the real UI** (`tests/ScreenClip.Tests/Fixtures/`):
- `secret-window.ps1` opens a 900×620 window holding four pure-red "secret" blocks (one with fake credential text) at seeded random positions, plus one pure-green block that must stay visible.
- `drive-clip.ps1` drives the app: fill in the report, list and pick the window, capture, enter the four areas, save. It then unzips the bundle and counts exact red and green pixels in the shared image.

| Seed | Capture | Secret (red) pixels in shared image | Kept (green) pixels | Bundle |
|---|---|---|---|---|
| 1–5 | 882×611 each | **0** in every bundle | 12,000 / 12,000 in every bundle | report.md + screenshot.png |

**Bugs found and fixed by the drive:**
- **Line breaks:** WinUI text boxes separate lines with `\r` alone, which merged every area into one invalid line. Now `\r`, `\r\n` and `\n` all separate areas, with a test.
- **DPI:** the app process isn't per-monitor DPI-aware, so the first captures came out 551×373 instead of 882×611. Capture now switches the thread to per-monitor V2 awareness.
- **Test counter:** the counter first flagged 5 reddish pixels, which turned out to be the PowerShell icon in the title bar. It now counts only the fixture's exact red.

**Limits.**
- Areas were typed as numbers; drag-to-hide was added on 2026-12-17 (below).
- Screenshots only; no video or GIF.
- Some windows (for example protected video, or windows that ignore `PrintWindow`) may capture black.
- The leak check proves the chosen areas are black. It can't know whether you chose the right areas.
- ScreenToGif 2.43.2 is installed but **not compared**: driving its editor needs computer use or a person.
- No timed tasks with QA users; the new strings are not localized.

`foundry check screen-clip`: 0 warnings, 16/16 tests (13 new). UIA drive: 0 unnamed buttons, text boxes or combo boxes.

## ScreenToGif 2.43.2 through its own window (2026-12-16)
One run on the seed-1 test window, driven with computer use. Steps:
- record the window with the Recorder;
- in the editor, cover each red area with a black filled rectangle (Image → Shapes);
- export the selected frame as PNG.

**Result:** 0 red pixels and all 12,000 green pixels kept, the same as this app on that case. The run found 5 near-red pixels, all in the PowerShell title-bar icon.

**ScreenToGif can produce a safe image, but only with care:**
- **Obfuscate is not a redaction.** Its options (pixelate, blur, darken, lighten) keep the colours, so with Obfuscate a pixelated red area stays red. A safe result needed the Shapes tool, plus changing the fill colour from transparent to opaque black.
- **It has no leak check.** Nothing confirms the saved image is clean. This app decodes the saved PNG again and refuses to save if a masked area still shows.
- **Unsafe defaults.** Saving defaults to a GIF on the OneDrive Desktop, which syncs to the cloud. Closing the editor keeps the unredacted recording in Recent Projects "for a few days".
- **About 20 steps.** Cover four areas and save: about 20 clicks and fields, including two buttons that did not respond to a click and needed their Alt+E shortcut.

**Limits:**
- One case only, run by me, not a timed user.
- The first recording also captured the Claude window over the test window. It was discarded and deleted.
- The difference here is in effort and safety checks, not in the final pixels. Whether that is ≥30 % faster for real users needs the user study (`docs/products/USER_STUDY_KIT.md`).

## Drag to hide, on the capture itself (2026-12-17)
Typed coordinates were the largest gap against ScreenToGif's editor, so the capture is now shown in the window and you can drag over what to hide.
- **Drag over an area** of the capture. It turns solid black at once, exactly as it will be saved, and a line is added to the areas list.
- **Edges round outward** to whole captured pixels, so the hidden area always covers everything under the box you drew (`Redaction.FromDrag`, with tests).
- **The text list stays the source of truth.** It is the keyboard and screen-reader route, and you can edit it. **Undo last area** removes the last line.
- **Layout:** the report fields sit on the left, and the capture and areas on the right. The window opens at 1280×860 effective pixels, capped to the screen and centred.

**Checked through the real UI** (seed 4; four drags by mouse with a small margin around each red block; then save):
- App check: 0 pixels leaked, 4 areas.
- Independent count of the saved PNG: **0 red pixels, and all 12,000 green pixels kept.**
- Typed-areas regression (`drive-clip.ps1`, seeds 1–5): still 0 red pixels and 12,000/12,000 green; no unnamed controls.
- `foundry check screen-clip`: 19/19 tests.

**Usability bugs found by dragging, and fixed:**
- **The capture filled only a 250 px strip.** It shared space with the Markdown preview, and the hide-areas list was below it, out of view. Fixed with the two-column layout.
- **The capture moved while you worked.** Adding an area made the list taller, and a two-line status did the same; each shrank the capture between drags. Both now have fixed heights.
- **The window opened too small,** so the capture showed as a thumbnail.

**Effort compared with ScreenToGif (action counts, not timed users):**
- From the window being chosen to a saved bundle with four areas, this app takes 6 actions: Capture, 4 drags, Save. The folder field is filled once.
- The ScreenToGif run on 2026-12-16 took about 20 clicks and fields for the same four areas (record, then Shapes, then fill colour, then export), with no leak check.

**Limits:**
- This is a count of actions in one run by me, not the brief's timed study with 10 QA users. The ≥30 % faster gate is **not shown**.
- Video/GIF capture is still not built.
- The new strings are not localized.
- No keyboard way to draw an area: the typed list is the keyboard route.

