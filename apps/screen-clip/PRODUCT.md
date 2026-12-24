# Bug Report Capsule

Status: released in the Microsoft Store 2026-12-24 (see the [tracker](../../docs/STORE_RELEASE_TRACKER.md)); not every release gate is met. No incumbent benchmark or user study.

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

**Checks:** `foundry check screen-clip` reports 0 warnings, Core 12/12 tests, WindowsTests 3/3. After the 2026-12-19 port: Core 33/33 (21 new), WindowsTests 3/3, 0 warnings; `foundry publish screen-clip --rid win-x64` (Native AOT) 0 warnings, launch check passed. ARM64 not built.

## Ported from the redaction branch (2026-12-19)
An unmerged branch (`products/bug-capsule-redaction`, 2026-12-16/17) built a second capture and redaction path. That path was not ported: this app keeps its own Graphics Capture, masks and verified bundle. Only what this version lacked was brought over.

**Redaction regression tests** (`RedactionRegressionTests`, 21 cases, all against this app's own code):
- masks partly outside the frame are clipped, and the visible part is fully covered;
- malformed or multi-line typed masks (`\r`, `\r\n`, `\n`) are refused, never merged;
- masking changes only the masked pixels and leaves the reviewed copy untouched;
- a single non-black channel value under a mask counts as a leak;
- drag conversion: outward rounding on a half-size preview, clipping to the picture, clicks add nothing, and the text form round-trips;
- the branch's seeded secret window, rebuilt in memory for seeds 1–5 (882×611, four red blocks, one 200×60 green block). Each block is masked by a fractional drag at 0.62 preview scale, exported and decoded: 0 red pixels and 12,000/12,000 green in every case.

**Hardening found by porting.** Drag-to-mask scaled both axes by the width ratio. If layout rounding gives the preview a slightly different height ratio, a box drawn to the bottom edge could stop one row short. For example, a 100×61 picture shown at 50×30 reached row 59 and left row 60 unmasked. The conversion is now `MaskRect.FromPreviewBox`, with a scale per axis and clipping to the picture. `DragUsesEachAxisScaleSoTheBottomRowIsNotMissed` covers it. Status of the bug:
- not reproduced in the running app;
- the preview showed the result, so a user could have seen the gap;
- export verification could not catch it, because the stored mask itself was one row short.

**Seeded secret window through the real UI** (`tests/ScreenClip.Tests/Fixtures/`; manual, needs a desktop; not run by CI):
- `secret-window.ps1` is the branch's fixture, unchanged.
- `drive-capsule.ps1` drives this app's UI by UI Automation: report fields, Refresh windows, pick the fixture, caption, Capture step, typed masks with Add mask, Export verified bundle. It then unzips the bundle and counts the fixture's exact colours.

Run on 2026-12-19 against the Native AOT x64 publish (0.0.445), seeds 1–5:
- 882×611 each, **0 red pixels** and 12,000/12,000 green in every bundle;
- the app reported "no unmasked pixels under any mask" each time;
- 0 unnamed buttons, edits or combo boxes.

Control run (`-Pad -3`, every mask 3 px too small): 4,986 red pixels (seed 1) and 4,806 (seed 2). This shows that the counter works. It also shows the known limit: the app's check proves the chosen areas are black, not that the right areas were chosen.

**Not verified:**
- **Real mouse drags.** A real-mouse drag drive was attempted on 2026-12-19 and dropped. A system dialog from another process covered the app, and no drag reached the preview. Drag is covered only by the unit tests above.
- **Preview layout.** The same attempt showed the layout at 150 % scale:
  - the window opened at 1440×727 physical pixels;
  - the lower part of an 882×611 capture sat below the scroll viewport, so the user must scroll to mask it;
  - this is not fixed.

## ScreenToGif 2.43.2 comparison (recorded on the branch, 2026-12-16; not re-measured)
One run on the seed-1 fixture window, driven with computer use on the branch's PC. ScreenToGif was not installed or run for this port. Steps:
- record the window;
- in the editor, cover each red block with a black filled rectangle (Image → Shapes);
- export the frame as PNG.

**Result:** 0 red pixels and 12,000/12,000 green, so the same final pixels as this app.

**Recorded differences:**
- **Obfuscate is not redaction.** Pixelate, blur, darken and lighten keep the colours, so a pixelated red area stayed red. A safe result needed Shapes with the fill changed from transparent to opaque black.
- **No leak check.** Nothing confirms that the saved image is clean.
- **Defaults.** Saving defaults to a GIF on a cloud-synced Desktop folder, and closing the editor keeps the unredacted recording in Recent Projects.
- **Effort.** About 20 clicks and fields for four areas. Two buttons needed their Alt+E shortcut.

The branch counted 6 actions for its own UI: capture, 4 drags, save. **This app's UI was not counted in a run.** By design it is 8 actions:
- choose the window;
- type the caption;
- Capture step;
- 4 drags;
- Export.

**Limits:**
- one case, run by an agent, not timed users;
- the difference is in effort and checks, not in final pixels;
- the brief's ≥30 % faster gate is **not shown** and needs the user study.

## Pending
- **Brief items not built:** recording (MP4/GIF), trim, ticket templates and export presets.
- **Capture gaps:** GPU-window ground-truth capture test, Windows 10/elevated/multi-monitor behaviour.
- **Incumbent comparison:**
  - ScreenToGif 2.43.2 was compared once, on the branch (see above).
  - Not yet done: the timed comparison on this app's UI with the same 15 s defect and a manual ticket template.
- **Drag drive:** real-mouse drags through the UI; preview fit at 150 % scale.
- **Brief study:** 10 QA users timing the task; blinded reviewers reproducing at least 8 of 10 seeded issues.
- **Release work:** AOT for both architectures, installer and signing.

## Evidence and release gate
See the [V2 product brief](../../docs/products/briefs/17-screen-clip.md). This is a bounded slice, not the full V2 specification. Superiority over ScreenToGif or Steps Recorder replacements is not claimed. No account, entitlement or release, and no backend beyond anonymous usage statistics (on by default, off in Settings).
