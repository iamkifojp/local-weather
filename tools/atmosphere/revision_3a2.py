# SPDX-License-Identifier: GPL-3.0-or-later
"""One paired steering round. Track lifetime never truncates diagnostic motion."""
from collections import defaultdict
import csv
from datetime import datetime
import gzip
import json
from pathlib import Path
from time import perf_counter

import numpy as np

from . import motion_3a2 as motion, tracks_3a2 as t
from .forcing_3a2 import Highs, Moving, correction

a = t.a
OUT = a.OUT/"revision"
ARMS = ("base", "scaled", "shear", "highs", "moving", "wobble")
SPEEDS = {"physical": 1., "matched": 1.4511782484419795}
PACE = .14202133964675534


def read(path):
    with path.open() as f:
        return list(csv.DictReader(f))


def save(name, rows):
    with (OUT/(name+".csv")).open("w") as f:
        writer = csv.DictWriter(f, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def inputs():
    hashes = json.loads((t.OUT/"motion.json").read_text())["hashes"]
    text = (a.DOC/"3a-steering-revision.md").read_text().split("```text")[1].split("```")[0]
    for line in text.strip().splitlines():
        digest, name = line.split()
        hashes[str(t.OUT/name)] = digest
    for path, digest in hashes.items():
        if a.p.compute_sha256(Path(path)) != digest:
            raise ValueError(path)
    return hashes


def weather_tick(stamp):
    date = datetime.fromisoformat(stamp)
    year = date.year-int(date.month < 3)
    season = ((date.month-3) % 12)//3
    start = datetime(year, 3+3*season, 1)
    end = datetime(year+1, 3, 1) if season == 3 else datetime(year, 6+3*season, 1)
    day = 60*((year-1990) % 3)-2.5+15*(season+(date-start)/(end-start))
    return round(day*t.DAY)


def earth():
    pairs, bend = read(a.OUT/"pairs.csv"), read(t.OUT/"bend.csv")
    keys = {(r["sid"], r["date"]) for r in pairs}
    outer = [r for r in bend if abs(float(r["lat"])) >= 25]
    clean = [r for r in outer if (r["sid"], r["date"]) not in keys]
    assert len(outer)-len(clean) == 79
    motion.bend_diagnostics(bend, keys, save)
    data, cache, _ = a.p.load_verified_1b_cache()
    grid = a.p.build_earth_inputs(data, cache, a.p.load_reference())[0]
    highs, moving = Highs(grid, 0), Moving(grid, 0)
    scores, basins, groups = [], [], []
    for sample, rows in (("original", pairs), ("bend", bend), ("outer", clean)):
        forcing = []
        for r in rows:
            x, y = float(r["lon"]), float(r["lat"])
            tick = weather_tick(r["date"])
            i = a.e.SEASON.index(r["season"])
            forcing.append((*highs.at(x, y, tick, False, i), *highs.at(x, y, tick, True, i),
                            *moving.at(x, y, tick)))
        static, wobble, low, upper = np.split(np.array(forcing).T, 4)
        effects = {
            "base": None,
            "shear": lambda w, l, h: (h-l)*(w/(1+np.hypot(*(h-l))/20)-w),
            "highs": lambda w, l, h: static,
            "wobble": lambda w, l, h: wobble,
            "moving": lambda w, l, h: low+w*(upper-low),
        }
        for arm, effect in effects.items():
            result = motion.score(sample, rows, adjustment=effect, drifts=(2,))
            for target, entries in zip((groups, basins, scores), result):
                target.extend(dict(arm=arm, **r) for r in entries)
    save("scores", scores)
    save("basins", basins)
    save("groups", groups)
    return dict(original=len(pairs), bend=len(bend), outer=len(clean))


def summarize(rows):
    bins = defaultdict(list)
    for row in rows:
        if row["start"] < 0:
            continue
        for world, hemi in (("all", "all"), (row["world"], "all"), (row["world"], row["hemi"])):
            bins[world, hemi, row["speed"], row["weight"], row["arm"]].append(row)
    results = []
    for (world, hemi, speed, w, arm), group in bins.items():
        long = [r for r in group if r["hours"] >= 120]
        turns = [r["turn"] for r in long if r["turn"] != ""]
        spread = np.ptp(np.percentile(turns, [10, 90])) if turns else 0
        share = len(turns)/len(long) if long else 0
        counts = {k: sum(bool(r[k]) for r in group) for k in
                  ("new_crossing", "free_crossing", "invalid", "jump", "oscillation", "land_gain",
                   "stall", "loop", "fast")}
        results.append(dict(world=world, hemisphere=hemi, speed=speed, weight=w, arm=arm,
                            n=len(group), **counts, limit=sum(r["hours"] == 336 for r in group),
                            five_days=len(long), turns=len(turns), fraction=share, spread=spread,
                            variety="small" if len(long) < 20 else .15 <= share <= .85 and spread >= 6))
    return results


def band(y):
    return int(np.searchsorted([5, 8, 10, 15, 20, 25, 30, 40], abs(y), side="right"))


def reference_speed(controls):
    fastest = defaultdict(float)
    for track in controls.values():
        for (x, y, _), (xx, yy, _) in zip(track, track[1:]):
            fastest[band(y)] = max(fastest[band(y)], np.degrees(a.displacement(x, y, xx, yy)[0])/6)
    return fastest


def inspect(key, track, control, scale, fastest):
    last = next(i for i, r in enumerate(track) if r["reason"])
    live = track[:last+1]
    first = track[0]
    flags = t.audit(track, control, scale)
    crossing = next((i for i, r in enumerate(track) if r["lat"]*first["lat"] < 0), None)
    flags["free_crossing"] = flags["new_crossing"]
    flags["new_crossing"] = flags["free_crossing"] and crossing <= last
    turn = next((abs(s["belt"]) for r, s in zip(live, live[1:-1]) if r["u"] < 0 <= s["u"]), "")
    speed = [np.hypot(r["u"], r["v"])*scale*t.PHYSICAL for r in live[:-1]]
    fast = any(rate > fastest.get(band(r["lat"]), np.inf)+1e-8 for r, rate in zip(live, speed))
    return dict(**key, start=first["tick"], hemi="N" if first["lat"] > 0 else "S",
                season=a.e.SEASON[int((first["tick"]/t.DAY+2.5) % 60//15)],
                lat=first["lat"], belt=first["belt"], drift=first["dv"],
                belt_drift=t.drift(first["belt"], 2)[1], initial_v=first["v"],
                hours=last*6, end=live[-1]["reason"], cross_hour=6*crossing if crossing else "",
                turn=turn, fast=fast, peak=max(speed),
                stall=any(t.distance(r, s) < 2.5 for r, s in zip(live, live[4:])),
                loop=t.distance(first, live[-1]) <= .1*sum(speed)*6, **flags)


def paths(path, controls, prior):
    name = path.stem.removeprefix("full-local-weather-")
    world, grid, _ = a.e.load_world(path)
    surface = t.Surface(path)
    wind, cold = t.Winds(name), t.Winds(name)
    highs, moving = Highs(grid, world.seed), Moving(grid, world.seed)
    assert np.max(abs(wind(-180, 12, -1)-cold(180, 12, t.YEAR-1))) < 1e-8
    assert np.max(abs(highs(-180, 12, -1)-highs(180, 12, t.YEAR-1))) < 1e-8
    fastest = reference_speed(controls)
    checks = []
    with gzip.open(OUT/(name+".csv.gz"), "wt", compresslevel=1) as out:
        writer = None
        for arm in ARMS:
            adjust = correction(arm, highs, moving)
            if adjust:
                for tick in (-1, t.YEAR):
                    targets = [adjust(wind(x, 12, tick), x, 12, tick, .25) for x in (-180, 180)]
                    assert np.max(abs(np.subtract(*targets))) < 1e-8
            for label, w in t.WEIGHTS.items():
                for speed, scale in SPEEDS.items():
                    def run(sid, fields):
                        return t.integrate(controls[sid][0], fields, surface, w, 2, PACE, scale, 6,
                                           correction=adjust, unrestricted=True)
                    replay = {}
                    for sid, control in controls.items():
                        key = dict(world=name, arm=arm, weight=label, speed=speed, id=sid)
                        track = run(sid, wind)
                        check = inspect(key, track, control, scale, fastest)
                        if arm == "base" and label == "1/4":
                            old = prior[name, speed, sid]
                            assert int(old["hours"]) == check["hours"]
                            assert old["new_crossing"] == str(check["new_crossing"])
                        checks.append(check)
                        if writer is None:
                            writer = csv.DictWriter(out, fieldnames=[*key, "active", *track[0]])
                            writer.writeheader()
                        for i, row in enumerate(track):
                            writer.writerow(dict(**key, active=i*6 <= check["hours"], **row))
                        replay[sid] = track
                    for sid in reversed(replay):
                        for r, s in zip(replay[sid], run(sid, cold), strict=True):
                            assert all(r[k] == s[k] or (k == "sea" and np.isnan(r[k]) and np.isnan(s[k]))
                                       for k in r)
            print(name, arm, flush=True)
    return checks


def main():
    OUT.mkdir(exist_ok=True)
    start = perf_counter()
    manifest = dict(hashes=inputs(), seed=-1401110502)
    manifest["observations"] = earth()
    manifest["earth_seconds"] = perf_counter()-start
    print(manifest["observations"], flush=True)
    worlds = t.calendar()
    prior = {(r["world"], r["variant"], r["id"]): r for r in read(a.DOC/"3a2/checks.csv")}
    checks = []
    for path in a.r.DEV:
        name = path.stem.removeprefix("full-local-weather-")
        rows = paths(path, worlds[name], prior)
        save(name+"-audit", rows)
        checks.extend(rows)
    summary = summarize(checks)
    save("summary", summary)
    manifest["seconds"] = perf_counter()-start
    (OUT/"manifest.json").write_text(json.dumps(manifest, indent=2))


if __name__ == "__main__":
    main()
