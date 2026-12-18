# Bug Report Capsule

Status: prototype. No signed installer, release approval, incumbent benchmark or user study.

## Implemented slice (2026-12-15)
A step-by-step bug report with pictures of one window the user chooses, solid masks, and a ZIP that is checked after it is written.

- **Capture:** the user picks one window from a list (visible, titled, not cloaked, not this app) and presses Capture step. Windows.Graphics.Capture records that window's own surface, so windows covering it are not included. There is no screen-region capture, input hook, keystroke text or automatic capture. Minimized or closed windows are refused. A single-colour result is not added, because that is what a blocked capture looks like.
- **Steps:** each capture needs a caption first. Steps can be removed.
- **Masks:** drag on the preview, or type `x,y,width,height` (keyboard path). Drawn masks round outward, so they never cover less than the drawn area. The preview shows the masked picture, which is what gets exported.
- **Report:** title, steps, expected and actual results, notes. The application name and version are optional and typed by the user. The Windows version is included only when its checkbox is ticked.
- **Export:**
  - Masks are burnt into the pixels before encoding, so no unmasked copy is written.
  - PNG frames carry only IHDR, IDAT and IEND, with no text, time or profile chunks. ZIP entry times are fixed at 1980-01-01.
  - The bundle is written to a temporary file, read back and verified, then moved into place. It never overwrites an existing file; a failed check leaves no file.
  - Verification:
    - the exact entry set (`report.md`, `metadata.json`, `steps/step-NN.png`);
    - chunk whitelist;
    - decoded pixels equal to the reviewed masked frame (SHA-256);
    - zero non-black pixels under any mask;
    - no privacy term in the text entries.
- **Privacy terms:** the Windows user name, computer name and profile path are checked case-insensitively (UTF-8 and UTF-16). If any appears in the title, fields, captions or environment values, the export is blocked and the status names the field. Values shorter than 3 characters are not checked.
- **Limits:** text inside pictures cannot be checked. The status line says pictures may show private information and must be masked.

## Evidence (this PC, Windows 11 10.0.26200, 150% scale)
**Stop condition (brief 17: capture must honour window boundaries).** A GDI quadrant window was captured under a topmost magenta window: 379,637 client pixels checked, 0 wrong, 0 covering-window pixels. This is `CaptureBoundaryTests`.

**Negative result, recorded so it is not retried.** `PrintWindow(PW_RENDERFULLCONTENT)` was tried first and dropped:
- A hardware-rendered WPF window came back with a white client area.
- After switching the thread to per-monitor DPI awareness, the GDI window came back with black quadrants: 298,597 of 380,029 pixels wrong.

**Not established yet:**
- **GPU-rendered ground truth.** A WPF window in the test host showed white in Graphics Capture, in PrintWindow and in a screen sample, so that window likely never rendered there; it is not counted. A WinUI 3 window (File Organizer) captured non-blank (193 colours) but has no ground truth.
- **Other configurations.** Windows 10 (capture border), elevated windows, mixed-DPI multi-monitor and protected content are untested.

**Redaction benchmark** (brief gate: zero seeded sensitive pixels in masked exported regions):
- 100 synthetic frames with more than 100,000 seeded secret pixels under 1–4 masks each, some extending past the frame edge: 0 leaked after export and decode.
- 40 random frames decoded by the Windows imaging codec (not our reader) equal the masked frames exactly.

**UI Automation drive** of the built app, in MTA:
- 0 unnamed interactive controls.
- Capture without a window was refused.
- A WinForms window with a yellow "SECRET-TOKEN-1234" label was captured, and the label's exact rectangle (31,77,300,45) was masked.
- A malformed mask was refused with guidance.
- The user name in the notes blocked the export, and no file was created.
- The clean export reported "1 step, 1 masked region".
- A second export to the same path was refused.
- An independent System.Drawing decode of the ZIP: 602×498, 0 yellow secret pixels, 0 non-black pixels under the mask, 253,686 window-green pixels. Neither text entry contains the user name or computer name.

**Checks:** `foundry check screen-clip` reports 0 warnings, Core 12/12 tests, WindowsTests 3/3.

## Pending
- **Brief items not built:** recording (MP4/GIF), trim, ticket templates and export presets.
- **Capture gaps:** GPU-window ground-truth capture test, Windows 10/elevated/multi-monitor behaviour.
- **Incumbent comparison:** ScreenToGif plus a manual ticket template, with the same 15 s defect. Installing it needs owner approval.
- **Brief study:** 10 QA users timing the task; blinded reviewers reproducing at least 8 of 10 seeded issues.
- **Release work:** AOT for both architectures, installer and signing.

## Evidence and release gate
See the [V2 product brief](../../docs/products/briefs/17-screen-clip.md). This is a bounded slice, not the full V2 specification. Superiority over ScreenToGif or Steps Recorder replacements is not claimed. No account, backend, telemetry, entitlement or release.
