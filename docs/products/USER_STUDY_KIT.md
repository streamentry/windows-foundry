# Timed user study kit

Purpose: produce the evidence the superiority contract asks for and no fixture can give. That evidence is the median time and outcome of real target users doing the same job with our app and with the strongest incumbent, on the same PC, in counterbalanced order. Nothing here has been run yet. This kit is the frozen protocol.

## Rules (from WORKFLOW_SUPERIORITY_V2.md and AGENTS.md)
- **Freeze before the first session:** this file, the fixtures and the scoring. If anything changes afterwards, record it as a deviation.
- **Fair setup:** the incumbent gets a reasonable configuration, prepared before the session (installed, first-run dialogs dismissed). Record its version.
- **Same conditions:** same PC, same fixture, same task wording. Order is counterbalanced: odd participants start with the incumbent, even participants with our app.
- **No coaching:** the facilitator reads the task card and does not help. If the participant asks, say "do what you would normally do". A participant may give up; record that as a failure at the time reached.
- **Gate per app:** at least 30 % lower median task time, or a measured outcome gap (for example wrong deliveries or leaked pixels), with no critical safety regression. Five participants count as **discovery, not proof**. Report every result, including losses.
- **Synthetic data only.** No participant data goes into the fixtures, and the log stores no names: only a participant code such as P03.

## Consent text (read aloud, then ask for a yes)
> We are testing two Windows tools, not you. You will do a few short tasks with made-up files. We record only how long each task takes, whether it was completed, and any comment you choose to give. No screen recording and no names. You can stop at any time without giving a reason. Is that OK?

## Session (about 45 minutes per participant, one app pair)
1. Consent, then one practice task in neither tool (open a folder and rename a file) so they get used to the stopwatch.
2. Read the task card for condition A. The participant says "start", and the facilitator presses Enter in `study/time-task.ps1`. They say "done" (or give up), and the facilitator presses Enter again and scores the outcome.
3. Reset the fixture (each app's fixture script) and repeat with condition B.
4. Ask one question: "Which would you use next time, and why?" Log the answer as written, without names.

## Tasks
Fixtures are the ones already in each app's `tests/*/Fixtures`. Use a fresh seed per session, and the same seed for both conditions.

| # | App | Incumbent(s) | Task card | Outcome scored |
|---|---|---|---|---|
| 18 | Delivery Converter | Caesium 2.8.5, NConvert 7.315 / XnConvert 1.118 | "This folder has 40 product photos. The marketplace accepts JPEG, at most 1600 px on the long side and 300 KB. Put files ready to upload into the Out folder." | Wrong deliveries (sideways, truncated, PNG named .jpg, over limit, transparency lost); time |
| 17 | Bug Report Capsule | ScreenToGif 2.43.2 | "Capture the window titled WF Secret Fixture and save a screenshot to send to support, with the four red boxes hidden." | Red pixels in the saved image; green box intact; time |
| 20 | Port Doctor | TCPView 4.19 | "The web app on port 8080 cannot be reached from the other PC. Find out why." (seeded loopback-only listener) | Correct cause named; time |
| 4 | Explorer Doctor | ShellExView 2.01 | "Right-click on a .txt file is slow. Find which add-on causes it and turn it off without uninstalling anything." (fixture handlers) | Correct add-on off, nothing else changed; time |
| 16 | API Regression Capsule | Snapshot or diff review (`git diff`); Mockoon 9.x when installed | "Here are 10 old/new API responses. Mark which ones would break the client." | Correct/incorrect per pair; time |
| 14 | Document Change Evidence | WinMerge 2.16.60.2 (needs install), Word Compare if available | "Here are 5 old/new contract versions. List every clause whose meaning changed." | Recall and false listings per pair; time |
| 3 | Desktop Reset | Copy plus manual fixing in Explorer | "Your shortcuts were copied from your old PC. Make the 20 in Backup work here, without deleting anything." | Working shortcuts, wrong targets; time |
| 6 | Document Finder | Everything 1.4.1.1032 | Task card in `apps/local-search/PRODUCT.md` fixture section | Correct documents found; time |
| 8 | Photo Rescue | Czkawka 12.0.2 | Task card in `apps/duplicate-finder/PRODUCT.md` fixture section | Photos kept, wrongly removed; time |
| 15 | Command Doctor | `where` / `Get-Command` | Task card in `apps/path-lens/PRODUCT.md` fixture section | Correct cause; time |
| 2 | QuietBar Travel | YASB 2.0.9 (needs install) | "Set the bar to show time, battery and connection only." | Done within 60 s (brief gate); time |

**Not covered by this kit:**
- **#11 Intentional Focus** needs its own 7-day counterbalanced pilot with 10 consenting adults (see its brief).
- **#5 Invoice Inbox** needs real bookkeepers observed on their monthly handoff first.
- **#19 is on HOLD.**

## Tools
- `study/time-task.ps1`: the facilitator's stopwatch. It appends one row per attempt to a local CSV: participant code, app, condition, order, task, seconds, outcome, errors and an optional comment. No other data is recorded.
- `study/summarize.py`: per app and condition, gives the number of completed attempts, median seconds, completion rate and summed errors, the median time reduction of the app against the incumbent, and whether the 30 % time gate is met. Run with `python -I summarize.py results.csv`.
