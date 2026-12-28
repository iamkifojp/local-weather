# SPDX-License-Identifier: GPL-3.0-or-later
"""Trial C2b: storms start at different strengths. See docs/atmosphere/c2b-starting-strength.md.

test                       the draw, and a short run that must match the saved storms when every start is 14 m/s
storms                     20 years of storms and their forecasts, once
paths | errors | towns     score them. Independent, so run them side by side
"""
import csv
from datetime import datetime
import hashlib
import pickle
import sys

import numpy as np

from . import births_3e as b, forecast_3d1 as fc, passage_3d2 as p, run_3d1, score_3d1, structure_3b as s, width_c2 as w

DOC, OUT = fc.Path("docs/atmosphere/c2b"), fc.Path(".local/atmosphere/c2b")
BASE = fc.OUT
MIDDLE, SPREAD, LOW, HIGH = 13., 2.2, 10.5, 21.     # Recorded first fixes: one in ten under 10.3, middle 12.9, one in ten over 15.4 m/s.
Frozen, first_size = s.StormState, s.initial_r_outer
_next = None


def start(sid):
    h = int.from_bytes(hashlib.blake2b(f"{sid}|start".encode(), digest_size=8).digest(), "big")
    return float(np.clip(MIDDLE+SPREAD*w.NormalDist().inv_cdf((h+.5)/2**64), LOW, HIGH))


def patch(draw=start):
    """The frozen code asks for a birth size and then builds the state at 14 m/s. Swap only that 14."""
    def size(seed, sid, radius=None):
        global _next
        _next = draw(sid)
        return first_size(seed, sid, radius)

    def state(v_max, *rest, **named):
        global _next
        if _next is not None:
            assert v_max == 14.
            v_max, _next = _next, None
        return Frozen(v_max, *rest, **named)
    s.initial_r_outer, s.StormState = size, state


def load(folder):
    with (folder/"actual_y0_19.pkl").open("rb") as g:
        return pickle.load(g)["paths"]


def test():
    z = np.array([start(n) for n in range(4000)])
    print("start 10/50/90 m/s", np.percentile(z, [10, 50, 90]).round(1), z.min(), z.max().round(1))
    env, chances, band, rules = fc.load_frozen_inputs()
    run = lambda: fc.run_actual(env, chances, band, rules, b.TRIES["game"], first=0, years=1, warmup=40)["paths"]
    patch(lambda sid: 14.)
    same = run()
    saved = {k: v for k, v in load(BASE).items() if k in same}
    # The last storms of the short run can still meet storms of the next year, so compare the first half.
    early = [k for k, v in same.items() if v[0]["tick"] < 30*p.t.DAY]
    assert early and all(repr(same[k]) == repr(saved[k]) for k in early)
    s.initial_r_outer, s.StormState = first_size, Frozen
    patch()
    new = run()
    assert all(abs(v[0]["v_max"]-start(k)) < 1e-9 for k, v in new.items())
    print("tests passed", len(early), "storms identical at 14 m/s;", len(new), "with varied starts")


def storms():
    assert not (OUT/"manifest.json").exists(), "run once already"
    OUT.mkdir(parents=True, exist_ok=True)
    patch()
    lows = BASE/"lows_20y.pkl"
    if lows.exists():
        (OUT/lows.name).write_bytes(lows.read_bytes())
    fc.OUT = OUT
    run_3d1.main()


def strengths(paths):
    kt = lambda r: r["v_max"] if "v_max" in r else float(r["kt"])*.514444 if r["kt"] else np.nan
    out = []
    for day in (0, 1, 2, 4):
        v = [kt(q[day*4]) for q in paths.values() if len(q) > day*4]
        out.append((day, *np.nanpercentile(v, [10, 50, 90])))
    return out


def paths():
    from . import score_3c6 as six
    env, chances = b.environment(), six.prev.read(six.OUT/"pools.pkl")
    truth = b.truth(25)
    seen = six.metrics(truth, None, chances)
    original = b.seasons([((datetime.fromisoformat(q[0]["date"]).timetuple().tm_yday-1)/365.25, q[0]["lat"]) for q in b.truth().values()])
    gap = abs(b.seasons(b.dated(six.prev.read(b.OUT/"births-4c-corrected.pkl")["game"], 60))["busy_n"]-original["busy_n"])
    base = dict(births=63.7, busy_n=seen["busy_n"]-gap)
    got, spread = {}, []
    for tag, folder in (("before", BASE), ("after", OUT)):
        q = load(folder)
        r = six.metrics(q, "game", chances)
        checks = six.prev.measures("game", r, seen, base, {}, q, env.surface, True)
        for key, bound in (("high", 8), ("turn", 2), ("sharp", 5)):
            checks.append(["game", key+" gap", r[key]-seen[key], -bound, bound, abs(r[key]-seen[key]) <= bound])
        got[tag] = {c[1]: c for c in checks if c[1] != "repeat"}
        spread += [(tag, *z) for z in strengths(q)]
    spread += [("recorded", *z) for z in strengths(truth)]
    rows = [dict(measure=k, before=got["before"][k][2], after=c[2], low=c[3], high=c[4], passed_before=got["before"][k][5], passed_after=c[5]) for k, c in got["after"].items()]
    DOC.mkdir(parents=True, exist_ok=True)
    keep, p.DOC = p.DOC, DOC
    p.write("path-measures", rows)
    p.write("strengths", [dict(storms=q[0], day=q[1], low=float(q[2]), middle=float(q[3]), high=float(q[4])) for q in spread])
    find = {(q[0], q[1]): np.array(q[2:]) for q in spread}
    marks = [dict(mark="no path measure that passed before now fails", value="; ".join(r["measure"] for r in rows if r["passed_before"] and not r["passed_after"]) or "none",
                  passed=not any(r["passed_before"] and not r["passed_after"] for r in rows))]
    a, z = find["after", 0], find["recorded", 0]
    marks.append(dict(mark="starting strengths within 1.5 m/s of recorded at the low, middle and high tenth", value=f"{a.round(1)} vs {z.round(1)}", passed=bool(abs(a-z).max() <= 1.5)))
    for day in (1, 2, 4):
        a, z = find["after", day], find["recorded", day]
        marks.append(dict(mark=f"spread of strengths on day {day} within 20% of recorded", value=f"{a.round(0)} vs {z.round(0)}", passed=bool(abs(a/z-1).max() <= .2)))
    p.write("marks-paths", marks)
    p.DOC = keep
    for r in (*rows, *spread, *marks):
        print(r)


def errors():
    home, fc.OUT, fc.DOC = fc.DOC, OUT, DOC/"forecasts"
    fc.DOC.mkdir(parents=True, exist_ok=True)
    score_3d1.main()
    read = lambda d: {(r["method"], int(r["lead_h"])): float(r["median_err_deg"]) for r in csv.DictReader((d/"errors_by_lead.csv").open())}
    old, new = read(home), read(fc.DOC)
    keep, p.DOC = p.DOC, DOC
    marks = []
    for lead in (24, 48, 72, 96, 120):
        k = "extrapolate_systems", lead
        rest = min(v for (m, h), v in new.items() if h == lead and m != k[0])
        marks.append(dict(mark=f"forecast miss at {lead} h within 10% of before, and best of four methods", value=f"{new[k]:.2f} vs {old[k]:.2f} deg, next best {rest:.2f}", passed=new[k] <= 1.1*old[k] and new[k] <= rest))
    p.write("marks-errors", marks)
    p.DOC = keep
    for r in marks:
        print(r)


def alerts(folder):
    """Gale warnings at the 12 colonies, with recorded widths. A warning is a forecast path whose gales cover the colony."""
    game = load(folder)
    with (folder/"issues_extrapolate_systems.pkl").open("rb") as g:
        issues = pickle.load(g)
    by = {}
    for (sid, tick), rows in issues.items():
        by.setdefault(sid, []).append((tick, rows))
    total = {k: [0, 0] for k in ((0, 24), (24, 48), (48, 72), (72, 120))}
    notice, length = [], []
    for sid, r in game.items():
        if len(r) < 2:
            continue
        for _, lon, lat in fc.COLONIES:
            if not w.close(r, lon, lat, 25):
                continue
            h = w.hourly(r, sid, lon, lat)
            on = h["wind"] >= 17.49
            first = None
            for tick, rows in sorted(by.get(sid, []), key=lambda q: q[0]):
                if not rows or (on.any() and tick >= h["hours"][on.argmax()]*p.t.HOUR):
                    continue
                x, y, v, size, lead = (np.array([q[k] for q in rows]) for k in ("lon", "lat", "v_max", "r_outer", "lead_h"))
                inside = p.away(x, y, lon, lat) < w.reach(v, w.width(sid, size, y), 17.49)
                if inside.any():
                    first = first if first is not None else tick
                    n = int(lead[inside.argmax()])
                    for (lo, hi), q in total.items():
                        if lo <= n < hi or n == hi == 120:
                            q[0] += 1
                            q[1] += not on.any()
            if on.any():
                length.append(int(on.sum()))
                notice.append(-1 if first is None else h["hours"][on.argmax()]-first/p.t.HOUR)
    n = np.array(notice)
    return dict(gale_visits=len(n), gale_hours_middle=float(np.median(length)), warned_share=float((n >= 0).mean()), warned_12h_share=float((n >= 12).mean()),
                notice_middle_h=float(np.median(n[n >= 0])), **{f"false_{lo}_{hi}h": q[1]/max(q[0], 1) for (lo, hi), q in total.items()})


def towns():
    keep, p.DOC = p.DOC, DOC
    DOC.mkdir(parents=True, exist_ok=True)
    rows = [dict(storms=tag, **alerts(folder)) for tag, folder in (("before", BASE), ("after", OUT))]
    p.write("alerts", rows)
    for r in rows:
        print(r)
    p.DOC = keep
    fc.OUT, w.DOC, w.OUT = OUT, DOC/"width", OUT
    w.run()


if __name__ == "__main__":
    dict(test=test, storms=storms, paths=paths, errors=errors, towns=towns)[sys.argv[1]]()
