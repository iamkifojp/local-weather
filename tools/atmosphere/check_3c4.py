# SPDX-License-Identifier: GPL-3.0-or-later
"""Final Earth check. See docs/atmosphere/3c4-earth-check.md for invocation order."""
from concurrent.futures import ProcessPoolExecutor
from datetime import datetime
from pathlib import Path
import csv
import json
import pickle
import secrets
import sys

import numpy as np
from PIL import Image

from . import births_3e as b, tracks_3a2 as t
from .maps_3c import panel
from .score_3c2 import falls

OUT = Path(".local/atmosphere/3c4")
DOC = Path("docs/atmosphere/3c4")
LENGTH = {"game": 60, "real": 365}


def cold():
    root = OUT/"cold"
    root.mkdir(parents=True)
    b.OUT, b.TABLE = root, root/"earth.tsv"
    b.prepare()


CACHE = b.OUT
WARM = (0, 1, 5, 10, 20, 30, 38, 40, 60)


def read(path):
    with path.open("rb") as f:
        return pickle.load(f)


def simulate(job):
    kind, mode, n = job
    b.OUT = CACHE if mode == "repeat" else OUT/"cold"
    env, chances, band = b.prepare(kind)
    first, years, warm = {"saved": (n, 4, 40), "restart": (44, 2, n)}.get(mode, (40, 20, 40))
    paths, log = b.season(env, chances, band, b.c.edge(), b.TRIES[kind], first, years, kind, warm)
    if mode == "restart":
        paths = cohort(paths, kind, 44)
    with (OUT/f"{kind}-{mode}-{n}.pkl").open("xb") as f:
        pickle.dump((paths, log), f)


def cohort(paths, kind, year):
    return {k: p for k, p in paths.items() if p[0]["tick"]//(LENGTH[kind]*t.DAY) == year}


def load(kind, mode="run", n=0):
    return read(OUT/f"{kind}-{mode}-{n}.pkl")


def maps():
    mask = b.environment().grid.land_frac
    obs = {k: p for k, p in b.truth().items() if p[0]["year"] == 1990}
    ref = b.old.load("Earth")["tracks"]["1.1"]
    groups = {"1990": obs, "1.1": {k: ref[k] for k in obs}}
    for kind in LENGTH:
        groups[kind] = cohort(load(kind)[0], kind, 40)
    order = list(groups)
    secrets.SystemRandom().shuffle(order)
    image = Image.new("RGB", (960, 4*396), "white")
    for i, name in enumerate(order):
        plate = panel(mask, list(groups[name].values()), (-180, 180, -72, 72), (960, 384))
        image.paste(plate, (0, i*396))
    DOC.mkdir(exist_ok=True)
    with (OUT/"key.json").open("x") as f:
        json.dump(order, f)
    image.save(DOC/"blind.png")


def run():
    jobs = [(k, mode, 0) for mode in ("run", "repeat") for k in LENGTH]
    jobs += [(k, "saved", y) for y in b.YEARS for k in LENGTH]
    jobs += [(k, "restart", d) for d in WARM for k in LENGTH]
    with ProcessPoolExecutor(6) as pool:
        for i, _ in enumerate(pool.map(simulate, jobs)):
            if i == 1:
                maps()


def describe(paths, kind, chances):
    def wind(q):
        return q["v_max"] if kind else float(q["kt"] or 0)*.514444

    dates = (b.dated(paths, LENGTH[kind]) if kind else
             [((datetime.fromisoformat(p[0]["date"]).timetuple().tm_yday-1)/365.25, p[0]["lat"])
              for p in paths.values()])
    row = b.summary(paths, 20 if kind else 30, wind) | b.places(paths, chances) | b.seasons(dates)
    peaks = [max(map(wind, p)) for p in paths.values()]
    near = [wind(q) for p in paths.values() for q in p if abs(q["lat"]) < 5 and wind(q)]
    turns = []
    for p in paths.values():
        # Local heading change between consecutive six-hour displacements.
        x, y = np.radians([[r[k] for r in p] for k in ("lon", "lat")])
        dx = np.diff(np.unwrap(x))*np.cos((y[1:]+y[:-1])/2)
        good = (np.hypot(dx, np.diff(y)) > 1e-9) & (np.diff([r["tick"] for r in p]) == 6*t.HOUR)
        angle = np.degrees(np.arctan2(np.diff(y), dx))
        turns.extend(abs((np.diff(angle)+180)%360-180)[good[1:] & good[:-1]])
    row.update(max=max(peaks), over80=100*np.mean(np.array(peaks) > 80),
               equator=np.median(near) if near else None, fixes=len(near),
               landfall=100*np.mean([bool(falls(p)) for p in paths.values()]),
               turn=np.median(turns), north_peak=int(np.argmax(b.months(dates)["N"]))+1,
               south_atlantic=sum(-65 <= p[0]["lon"] < 20 and p[0]["lat"] < 0 for p in paths.values()))
    for lat in (55, 60):
        row[f"past{lat}"] = 100*np.mean([any(abs(q["lat"]) >= lat for q in p) for p in paths.values()])
    return row


def measures(kind, r, obs, base, log, paths, surface, same):
    game = kind == "game"
    marks = []

    def add(name, value, low, high):
        marks.append([kind, name, value, low, high, bool(value is not None and low <= value <= high)])

    add("births/year", r["births"], base["births"] if game else .9*obs["births"], 1.1*obs["births"])
    add("spacing violations", len(b.crowded(paths, surface)), 0, 0)
    add("crossings", r["crossings"], 0, 0)
    for key in ("peak", "p90"):
        add(key, r[key], .8*obs[key], 1.2*obs[key])
    for key, limit in (("past30", 5), ("edge", 8), ("pockets", 6),
                       ("busy_s", 15 if game else 10), ("busy_n", abs(base["busy_n"]-obs["busy_n"])),
                       ("past55", 2)):
        add(key+" gap (pp)", r[key]-obs[key], -limit, limit)
    for key, limit in (("quiet_n", 5), ("quiet_s", 5), ("max", 100), ("over80", 1.5), ("equator", 20)):
        add(key, r[key], 0, limit)
    add("past60", r["past60"], 100/len(paths), 2.5)
    if game:
        add("repeat", int(same), 1, 1)
    else:
        add("cancelled %", 100*log["cancelled"]/log["raw"], 0, 15)
    return marks


def delta(x, y):
    return [len(x.keys()-y.keys()), len(y.keys()-x.keys()),
            sum(repr(x[k]) != repr(y[k]) for k in x.keys() & y.keys())]


def audit(paths, kind, surface):
    span = LENGTH[kind]*t.DAY
    day5 = missing = wrap = boundary = bad = water = 0
    for p in paths.values():
        for i, r in enumerate(p):
            bad += int(r["age"] != i*6 or r["tick"] != p[0]["tick"]+i*6*t.HOUR)
            day5 += int(r["age"] == 120)
            if not np.isfinite(r["sea"]):
                missing += 1
                water += int(r["land"] < 1)
                bad += int(not np.isfinite([r[k] for k in ("v_max", "lon", "lat", "u", "v")]).all())
            if not i:
                continue
            q = p[i-1]
            seam = abs(r["lon"]-q["lon"]) > 180
            new = q["tick"]//span != r["tick"]//span
            wrap += int(seam)
            boundary += int(new)
            if seam or new:
                mid = b.cal.point(p, q["tick"]+3*t.HOUR, surface)
                d = lambda a, z: np.degrees(b.a.displacement(a["lon"], a["lat"], z["lon"], z["lat"])[0])
                bad += int(abs(d(q, mid)+d(mid, r)-d(q, r)) > 1e-5 or not -180 <= mid["lon"] < 180)
    ledger = b.f.Ledger()
    ledger.add("self", [dict(tick=0, lon=179.9, lat=12, v_max=50, r_outer=5, land=0, u=2, v=0)])
    query = (-179.9, 12, 6*t.HOUR)
    own, foreign = (ledger.wake(*query, sid) for sid in ("self", "other"))
    bad += int(own != (0., 0.) or min(foreign) <= 0)
    return dict(day5=day5, missing=missing, missing_nonland=water, wrap=wrap, boundary=boundary,
                self_wake=own, foreign=foreign, errors=bad)


def score():
    if not (DOC/"verdict.md").exists():
        raise RuntimeError("Record the anonymous verdict first")
    saved = read(CACHE/"births-4c-corrected.pkl")
    env, chances, _ = b.prepare()
    obs = describe(b.truth(), None, chances)
    rows, marks, checks = {"observed": obs}, [], {}
    for kind in LENGTH:
        paths, log = load(kind)
        baseline = describe(saved[kind], kind, chances)
        rebuilt = {(y, k): p for y in b.YEARS for k, p in load(kind, "saved", y)[0].items()}
        same = repr((paths, log)) == repr(load(kind, "repeat"))
        year = cohort(paths, kind, 44)
        checks[kind] = dict(audit=audit(paths, kind, env.surface), repeat=same, log=log,
                            saved_delta=delta(saved[kind], rebuilt), year44=len(year),
                            restart={d: delta(year, load(kind, "restart", d)[0]) for d in WARM})
        rows[kind+" 4c"] = baseline
        rows[kind] = describe(paths, kind, chances)
        marks.extend(measures(kind, rows[kind], obs, baseline, log, paths, env.surface, same))
    with (DOC/"marks.csv").open("x") as f:
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["calendar", "measure", "value", "minimum", "maximum", "pass"])
        w.writerows(marks)
    for name, data in (("checks", checks), ("results", rows)):
        (DOC/(name+".json")).write_text(json.dumps(data, indent=2, default=float)+"\n")


if __name__ == "__main__":
    {"cold": cold, "run": run, "score": score}[sys.argv[1]]()
