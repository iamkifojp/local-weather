# SPDX-License-Identifier: GPL-3.0-or-later
"""Paired comparisons from saved tracks only."""
from collections import defaultdict
import csv
import gzip
from itertools import combinations, groupby

import numpy as np

from . import band_evidence_3a2 as charts
from .review_3a2 import gap, position
from .variety_3a2 import ARMS, OUT, a, rev, t, trial

DOC = a.DOC/"3a2/variety"


def distances(points, sources, starts, variants, out, doc):
    pairs = []
    for world, times in starts.items():
        births = [sid for sid in times if times[sid] >= 0]
        for s, j in combinations(births, 2):
            if sources[world][s] != sources[world][j]:
                continue
            d = (times[s]-times[j]) % t.YEAR
            days = min(d, t.YEAR-d)/t.DAY
            label = next(k for k, hi in zip(("0-2", "2-5", "5-10", ">10"), (2, 5, 10, 30)) if days <= hi)
            row = dict(world=world, source=sources[world][s], first=s, second=j, days=days, bin=label)
            for arm, ends in points.items():
                p, q = ends[world, s], ends[world, j]
                row[arm] = gap(p, q) if p is not None and q is not None else ""
            pairs.append(row)
    fixed = defaultdict(dict)
    for r in rev.read(out/"repeats.csv"):
        fixed[r["world"], r["id"]][r["arm"], int(r["year"])] = (
            (float(r["lon"]), float(r["lat"])) if r["alive"] == "True" else None)
    for (world, sid), ends in fixed.items():
        for i, j in combinations(range(3), 2):
            row = dict(world=world, source=sources[world][sid], first=sid, second=f"{i}-{j}",
                       days=0, bin="fixed", calendar="")
            for arm in variants:
                alive = all(ends[arm, year] is not None for year in range(3))
                row[arm] = gap(ends[arm, i], ends[arm, j]) if alive else ""
            pairs.append(row)
    trial.save("pairs", pairs, doc)
    results = []
    for label in ("0-2", "2-5", "5-10", ">10", "fixed"):
        arms = variants if label == "fixed" else tuple(points)
        for cohort in ("common", "own"):
            for arm in arms:
                needed = arms if cohort == "common" else ([arm] if label == "fixed" else ["calendar", arm])
                rows = [r for r in pairs if r["bin"] == label and all(r[k] != "" for k in needed)]
                results.append(dict(bin=label, cohort=cohort, arm=arm, n=len(rows),
                                    median=np.median([r[arm] for r in rows]),
                                    calendar=np.median([r["calendar"] for r in rows]) if label != "fixed" else ""))
    trial.save("separation", results, doc)


def observations(variants, out, doc):
    for name in ("scores", "basins"):
        rows = [r for r in rev.read(out/(name+".csv")) if r["weight"] in {"model_"+k for k in variants}]
        def key(r):
            return tuple(r.get(k) for k in ("sample", "split", "basin", "season"))
        control = {key(r): float(r["vector"]) for r in rows if r["weight"] == "model_band" and r["vector"]}
        for r in rows:
            r["delta_vector"] = float(r["vector"])-control[key(r)] if r["vector"] else ""
            r["worse"] = r["delta_vector"] > 0 if r["vector"] else ""
        trial.save(name, rows, doc)


def main(variants=ARMS, out=OUT, doc=DOC, titles=("Moving systems", "Wobble", "Moving systems + wobble")):
    doc.mkdir(exist_ok=True)
    worlds = t.calendar()
    sources, starts = defaultdict(dict), defaultdict(dict)
    for r in rev.read(a.OUT/"calendar.csv"):
        sources[r["world"]][r["id"]] = r["source"]
        starts[r["world"]][r["id"]] = int(r["start"])
    points = {arm: {} for arm in ("calendar", *variants)}
    speeds = {}
    for world, births in worlds.items():
        speeds[world] = rev.reference_speed(births)
        for sid, control in births.items():
            points["calendar"][world, sid] = position(control, 120)
    paths = defaultdict(lambda: defaultdict(dict))
    slow, fast = [], []
    with gzip.open(out/"tracks.csv.gz", "rt") as f:
        for (world, arm, sid), rows in groupby(csv.DictReader(f), lambda r: (r["world"], r["arm"], r["id"])):
            live = [{k: float(r[k]) for k in ("lon", "lat", "tick", "u", "v", "target_u", "target_v",
                                               "du", "dv", "band_u", "band_v")} for r in rows if r["active"] == "True"]
            path = [(r["lon"], r["lat"], r["tick"]) for r in live]
            points[arm][world, sid] = position(path, 120)
            paths[world][arm][sid] = path
            key = dict(world=world, arm=arm, id=sid, speed="physical", prior=starts[world][sid] < 0)
            windows, peak = charts.cases(key, live, speeds[world])
            slow.extend(windows)
            if peak:
                fast.append(peak)
    trial.save("slow", slow, out)
    trial.save("fast", fast, doc)
    distances(points, sources, starts, variants, out, doc)
    observations(variants, out, doc)
    for path in a.r.DEV:
        world = path.stem.removeprefix("full-local-weather-")
        _, grid, _ = a.e.load_world(path)
        for arm, title in zip(variants[1:], titles, strict=True):
            folder = doc/arm
            folder.mkdir(exist_ok=True)
            charts.draw(world, grid, {"Retained band": paths[world]["band"], title: paths[world][arm]},
                        sources[world], starts[world], folder)


if __name__ == "__main__":
    main()
