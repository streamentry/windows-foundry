"""Summarize USER_STUDY_KIT.md results: per app and condition, median time, completion rate and errors, and whether the
app meets the >=30 % median-time gate against the incumbent. Usage: python -I summarize.py results.csv"""
import csv, statistics, sys
from collections import defaultdict

rows = list(csv.DictReader(open(sys.argv[1], encoding="utf-8-sig")))
by = defaultdict(list)
for r in rows:
    by[(r["app"], r["condition"])].append(r)
apps = sorted({a for a, _ in by})
print("app | condition | n | median s | completed | errors")
for app in apps:
    medians = {}
    for cond in ("incumbent", "app"):
        rs = by.get((app, cond), [])
        if not rs:
            continue
        secs = [float(r["seconds"]) for r in rs]
        medians[cond] = statistics.median(secs)
        done = sum(r["outcome"] == "completed" for r in rs)
        errs = sum(int(r["errors"]) for r in rs)
        print(f"{app} | {cond} | {len(rs)} | {medians[cond]:.1f} | {done}/{len(rs)} | {errs}")
    if len(medians) == 2:
        cut = 1 - medians["app"] / medians["incumbent"]
        n = min(len(by[(app, "app")]), len(by[(app, "incumbent")]))
        verdict = "meets 30 % time gate" if cut >= 0.30 else "does not meet 30 % time gate"
        note = " (discovery only: fewer than 6 participants)" if n < 6 else ""
        change = f"{cut:.0%} lower" if cut >= 0 else f"{-cut:.0%} higher"
        print(f"  -> median time {change} than the incumbent: {verdict}{note}; check outcome gap and safety separately")
