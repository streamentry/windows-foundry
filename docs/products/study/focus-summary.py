"""Summarize the Intentional Focus pilot diary (USER_STUDY_KIT.md): per condition, unwanted switches per focus
session, disruptions and emergency failures, and whether the brief's gate is met. Usage: python -I focus-summary.py diary.csv"""
import csv, sys
from collections import defaultdict

rows = [r for r in csv.DictReader(open(sys.argv[1], encoding="utf-8-sig")) if r["condition"] in ("T", "C", "I")]
by = defaultdict(lambda: {"days": 0, "sessions": 0, "switches": 0, "disruptions": 0, "failures": 0})
for r in rows:
    c = by[r["condition"]]
    c["days"] += 1
    c["sessions"] += int(r["sessions"])
    c["switches"] += int(r["unwanted_switches"])
    c["disruptions"] += int(r["disruptions"])
    c["failures"] += r["emergency_needed"] == "true" and r["emergency_worked"] != "true"
names = {"T": "timer-only", "C": "checkpoint", "I": "incumbent"}
rate = {}
print("condition | days | sessions | unwanted switches per session | disruptions | emergency failures")
for k in ("T", "C", "I"):
    c = by.get(k)
    if not c:
        print(f"{names[k]} | 0 | - | - | - | -")
        continue
    rate[k] = c["switches"] / c["sessions"] if c["sessions"] else None
    shown = f"{rate[k]:.2f}" if rate[k] is not None else "-"
    print(f"{names[k]} | {c['days']} | {c['sessions']} | {shown} | {c['disruptions']} | {c['failures']}")
people = len({r["participant"] for r in rows})
if all(rate.get(k) for k in ("T", "C", "I")):
    vs_t = 1 - rate["C"] / rate["T"]
    vs_i = 1 - rate["C"] / rate["I"]
    no_more_disruption = by["C"]["disruptions"] <= by["T"]["disruptions"]
    failures = sum(c["failures"] for c in by.values())
    met = vs_t >= 0.2 and vs_i >= 0.2 and no_more_disruption and failures == 0
    print(f"checkpoint vs timer-only: {vs_t:.0%} fewer; vs incumbent: {vs_i:.0%} fewer; "
          f"disruptions not above timer-only: {no_more_disruption}; emergency failures: {failures}")
    print(f"gate (>=20 % fewer than both, no more disruption, 0 emergency failures): {'met' if met else 'NOT met'}"
          f" with {people} participants" + (" (pilot, not proof)" if people < 30 else ""))
else:
    print("gate: not computable yet (a condition has no sessions or no unwanted switches)")
