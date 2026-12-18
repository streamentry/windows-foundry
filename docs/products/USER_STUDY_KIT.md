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
| 17 | Bug Report Capsule | ScreenToGif 2.43.2 | "Capture the window titled WF Secret Fixture and save a screenshot to send to support, with the four red boxes hidden." Use the drag-to-hide build (branch `products/bug-capsule-redaction`, 2026-12-17 or later). | Red pixels in the saved image; green box intact; time |
| 20 | Port Doctor | TCPView 4.19 | "The web app on port 8080 cannot be reached from the other PC. Find out why." (seeded loopback-only listener) | Correct cause named; time |
| 4 | Explorer Doctor | ShellExView 2.01 | "Right-click on a .txt file is slow. Find which add-on causes it and turn it off without uninstalling anything." (fixture handlers) | Correct add-on off, nothing else changed; time |
| 16 | API Regression Capsule | Snapshot or diff review (`git diff`); Mockoon 9.x when installed | "Here are 10 old/new API responses. Mark which ones would break the client." | Correct/incorrect per pair; time |
| 14 | Document Change Evidence | WinMerge 2.16.60.2 (needs install), Word Compare if available | "Here are 5 old/new contract versions. List every clause whose meaning changed." | Recall and false listings per pair; time |
| 3 | Desktop Reset | Copy plus manual fixing in Explorer | "Your shortcuts were copied from your old PC. Make the 20 in Backup work here, without deleting anything." | Working shortcuts, wrong targets; time |
| 6 | Document Finder | Everything 1.4.1.1032 | Task card in `apps/local-search/PRODUCT.md` fixture section | Correct documents found; time |
| 8 | Photo Rescue | Czkawka 12.0.2 | Task card in `apps/duplicate-finder/PRODUCT.md` fixture section | Photos kept, wrongly removed; time |
| 15 | Command Doctor | `where` / `Get-Command` | Task card in `apps/path-lens/PRODUCT.md` fixture section | Correct cause; time |
| 2 | QuietBar Travel | TrafficMonitor 1.86 Lite (portable; YASB was skipped by the owner) | "Set the bar to show time, battery and connection only." TrafficMonitor has no clock or battery item, so with it the task is "show CPU, memory and network only"; report the two as different tasks, not a paired time. | Done within 60 s (brief gate); time |
| 7 | ClipBox | CopyQ 17.0.0 (separate session `--session=study`, deleted afterwards); Windows clipboard history (Win+V) as a second baseline | See "ClipBox retrieval task" below | Correct pastes; secrets retained afterwards; time |

### ClipBox retrieval task
The brief's open gate is retrieval of recurring snippets, so the task repeats the same few snippets.
- **Setup:** a synthetic "support reply" form opened in Notepad (`study/clipbox-form.txt`, five blanks repeated three times) and a source note with the five snippets: a fake ticket template, a fake account ID, a fake address, a fake order number and a fake integration key `FAKE-INTEGRATION-KEY-…` (the secret; it is deliberately not in a real key format, so secret scanners do not flag the kit).
- **Task card:** "Copy each of the five items from the note once. Then fill all 15 blanks in the form using your clipboard tool, without going back to the note."
- **ClipBox setup:** opt-in capture with Notepad allowed. **CopyQ / Win+V:** defaults.
- **Scored:** time; blanks filled correctly; and, after the task, whether the fake key is still stored (ClipBox: search "FAKE-INTEGRATION"; CopyQ: its history; Win+V: the history panel).

**Not covered by this kit:**
- **#11 Intentional Focus** has its own 7-day pilot protocol below.
- **#5 Invoice Inbox** needs real bookkeepers observed on their monthly handoff first.
- **#19 is on HOLD.**

## Tools
- `study/time-task.ps1`: the facilitator's stopwatch. It appends one row per attempt to a local CSV: participant code, app, condition, order, task, seconds, outcome, errors and an optional comment. No other data is recorded.
- `study/summarize.py`: per app and condition, gives the number of completed attempts, median seconds, completion rate and summed errors, the median time reduction of the app against the incumbent, and whether the 30 % time gate is met. Run with `python -I summarize.py results.csv`.
- `study/clipbox-source.txt` and `study/clipbox-form.txt`: the ClipBox retrieval task (all values fake).
- `study/focus-diary.ps1`: the Intentional Focus evening diary. It appends one row of counts and yes/no answers to a local CSV, and asks again on invalid input.
- `study/focus-summary.py`: the pilot summary and gate check. Run with `python -I focus-summary.py diary.csv`. `study/sample-diary.csv` is made-up data for checking the script, not results.

## Intentional Focus 7-day pilot (#11)
The brief's gate is not a timed task: 20 % fewer self-reported unwanted switches than timer-only and than the configured incumbent, with no increase in disrupted necessary work and with emergency access always working. Nothing here has been run.

**Participants:** 10 consenting adults who say they switch away from work more than they want to. They use their own PC for their own work. No mental-health claims are made, and no screening questions about health are asked.

**Conditions** (two working days each, then day 7 free choice):
- **T: timer-only:** Intentional Focus with no apps listed.
- **C: checkpoint:** Intentional Focus with the participant's own distracting apps listed (they choose them; the facilitator never sees them).
- **I: incumbent:** Cold Turkey Blocker Free 4.9.2 with a website block of the participant's own distracting sites, breaks "None" (the only free option), unlocked so it can always be turned off. Note that the free version cannot act on apps.

**Order** (counterbalanced, one per participant code):

| P01, P07 | P02, P08 | P03, P09 | P04, P10 | P05 | P06 |
|---|---|---|---|---|---|
| T C I | T I C | C T I | C I T | I T C | I C T |

**Each evening** the participant fills in the diary with `study/focus-diary.ps1`, or on paper with the same fields:
- focus sessions started today;
- unwanted switches, as a best estimate (for C, the counts the app shows at "End session" may help);
- necessary work disrupted by the tool (how many times);
- whether emergency access was needed, and whether it worked.

No app names, sites, window titles or work content are recorded.

**Analysis** (`python -I study/focus-summary.py diary.csv`), per condition:
- unwanted switches per focus session;
- disruptions;
- emergency failures;
- the gate: C at least 20 % below both T and I, C disruptions not above T, and 0 emergency failures.

With 10 people this is a pilot, not proof. Report every result, including losses.

**Stop condition (brief):** hold if the checkpoints themselves increase friction, or if participants do not keep using it.
