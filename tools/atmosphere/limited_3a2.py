# SPDX-License-Identifier: GPL-3.0-or-later
"""Registered in docs/atmosphere/3a-limited.md."""
import csv
import gzip
import json
from datetime import datetime
from itertools import combinations
from math import hypot
from time import perf_counter

import numpy as np

from . import review_wobble_3a2 as review
from .regional_3a2 import anomaly, v

a, t, rev = v.a, v.t, v.rev
OUT, DOC = a.OUT/"limited", a.DOC/"3a2/limited"
SCALE = {"1": 1., "1.5": 1.5, "2": 2.}
SOLO = tuple("W"+s for s in SCALE)
ARMS = ("band", "regional", *SOLO, *("L"+s for s in SCALE))


def limited(u, w):
    factor = 1/np.sqrt(1+(u*u+w*w)/9)
    return u*factor, w*factor


class Trial(v.VariableBand):
    seed = None

    def perturb(self, x, y, tick, season=None):
        if self.arm == "band":
            return 0., 0.
        seed = self.systems.bg.world_seed if self.seed is None else self.seed
        du, dv = anomaly(seed, x, y, tick)
        if self.arm.startswith("W"):
            return du*SCALE[self.arm[1:]], dv*SCALE[self.arm[1:]]
        flow = self.systems.at(x, y, tick)
        u, w = self.blend(flow[:2], flow[2:], **self.weights(y))
        if self.arm == "regional":
            return u+du, w+dv
        u, w = limited(u, w)
        scale = SCALE[self.arm[1:]]
        return float(u+du*scale), float(w+dv*scale)


def tracks():
    start = perf_counter()
    hashes = rev.inputs()
    OUT.mkdir(exist_ok=True)
    DOC.mkdir(exist_ok=True)
    worlds = t.calendar()
    checks, repeats = [], []
    with gzip.open(OUT/"tracks.csv.gz", "wt", compresslevel=1) as out:
        writer = csv.DictWriter(out, fieldnames=None)
        for path in a.r.DEV:
            name = path.stem.removeprefix("full-local-weather-")
            v.simulate(path, worlds[name], writer, checks, repeats, ARMS, Trial)
    assert len(checks) == 441*len(ARMS) and len(repeats) == 425*len(ARMS)*3
    v.trial.save("audit", checks, DOC)
    v.trial.save("summary", rev.summarize(checks), DOC)
    v.trial.save("repeats", repeats, OUT)
    (OUT/"manifest.json").write_text(json.dumps(dict(hashes=hashes, seconds=perf_counter()-start), indent=2))


def seeds():
    from .review_3a2 import gap
    worlds = t.calendar()
    results = []
    for seed in range(1, 6):
        sample = {arm: [] for arm in SOLO}
        for path in a.r.DEV:
            name = path.stem.removeprefix("full-local-weather-")
            wind, surface = t.Winds(name), t.Surface(path)
            fields = {arm: Trial(wind, arm, None, None) for arm in SOLO}
            for band in fields.values():
                band.seed = seed
            for control in worlds[name].values():
                x, y, start = control[0]
                if start < 0:
                    continue
                ends = {}
                for arm, band in fields.items():
                    for year in range(3):
                        birth = x, y, start % t.YEAR + year*t.YEAR
                        rows = t.integrate(birth, wind, surface, .25, 2, rev.PACE, 1., 6, band=band)
                        if len(rows) > 20:
                            ends[arm, year] = rows[20]["lon"], rows[20]["lat"]
                if len(ends) == 9:
                    for arm in SOLO:
                        sample[arm].extend(gap(ends[arm, i], ends[arm, j]) for i, j in combinations(range(3), 2))
        for arm, values in sample.items():
            results.append(dict(seed=seed, arm=arm, n=len(values), **quartiles(values)))
        print("seed", seed, flush=True)
    v.trial.save("seeds", results, DOC)


def quartiles(values):
    return dict(zip(("q25", "median", "q75"), np.percentile(values, [25, 50, 75])))


def earth():
    data, cache, _ = a.p.load_verified_1b_cache()
    grid = a.p.build_earth_inputs(data, cache, a.p.load_reference())[0]
    moving = v.VariableBand(None, "moving", v.Moving(grid, 0), None)
    pairs = rev.read(a.OUT/"pairs.csv")
    samples = {"original": pairs, "bend": rev.read(t.OUT/"bend.csv"),
               "NW": [r for r in pairs if r["basin"] == "NW Pacific" and float(r["kt"]) >= 64]}
    result = {}
    for name, rows in samples.items():
        x, y = [np.array([float(r[k]) for r in rows]) for k in ("lon", "lat")]
        tick = np.array([rev.weather_tick(r["date"]) for r in rows])
        dates = [datetime.fromisoformat(r["date"]) for r in rows]
        spread = tick+np.array([(d.year-(d.month < 3)-1990)//3 for d in dates])*3*t.YEAR
        band = review.predictions(rows)["model_band"]
        m = np.array([moving.perturb(p, q, int(k)) for p, q, k in zip(x, y, tick)]).T
        bounded = band+limited(*m)
        for seed in range(20):
            delta = review.anomaly(seed, x, y, spread)
            fields = {"band": band, "regional": band+m+delta}
            for s, scale in SCALE.items():
                fields["W"+s] = band+scale*delta
                fields["L"+s] = bounded+scale*delta
            for r in rev.motion.score(name, rows, drifts=(2,), bands=fields)[2]:
                result[name, r["split"], r["weight"], seed] = r["vector"]
        print(name, flush=True)
    scores = []
    for parts in (("original", "bend"), ("NW",), ("original",), ("bend",)):
        for arm in ARMS:
            for split in ("even", "odd"):
                values = [np.mean([result[p, split, arm, s] for p in parts]) for s in range(20)]
                scores.append(dict(sample="+".join(parts), arm=arm, split=split, mean=np.mean(values),
                                   minimum=min(values), maximum=max(values)))
    v.trial.save("earth", scores, DOC)


def report():
    from collections import defaultdict
    from itertools import groupby
    from . import variety_evidence_3a2 as evidence
    worlds = t.calendar()
    sources, starts = defaultdict(dict), defaultdict(dict)
    for r in rev.read(a.OUT/"calendar.csv"):
        sources[r["world"]][r["id"]] = r["source"]
        starts[r["world"]][r["id"]] = int(r["start"])
    points = {arm: {} for arm in ("calendar", *ARMS)}
    for world, births in worlds.items():
        for sid, control in births.items():
            points["calendar"][world, sid] = evidence.position(control, 120)
    paths = defaultdict(dict)
    peaks = {}
    flags = set()
    for r in rev.read(DOC/"audit.csv"):
        if r["free_crossing"] == "True":
            flags.add((r["world"], r["id"]))
    # Include earlier moving-only extremes even if the unlimited pair missed them.
    for r in review.tracks("variety", ("moving",), {(w, s): k for w in starts for s, k in starts[w].items()}):
        if hypot(float(r["u"]), float(r["v"])) >= 19:
            flags.add((r["world"], r["id"]))
    with gzip.open(OUT/"tracks.csv.gz", "rt") as f:
        for (world, sid, arm), rows in groupby(csv.DictReader(f), lambda r: (r["world"], r["id"], r["arm"])):
            key = world, sid
            year = starts[world][sid]//t.YEAR
            entry = peaks.setdefault(key, dict(world=world, id=sid, year=year))
            path = []
            added = speed = full = 0.
            for r in rows:
                current = hypot(float(r["u"]), float(r["v"]))
                full = max(full, current)
                if r["active"] != "True":
                    continue
                x, y = float(r["lon"]), float(r["lat"])
                path.append((x, y, int(r["tick"])))
                flow = [float(r[k]) for k in ("low_u", "low_v", "high_u", "high_v")]
                u, w = Trial.blend(flow[:2], flow[2:], **Trial.weights(y))
                added = max(added, hypot(float(r["band_u"])-u, float(r["band_v"])-w))
                speed = max(speed, current)
            points[arm][key] = evidence.position(path, 120)
            paths[world][arm, sid] = path
            entry[arm+"_added"], entry[arm], entry[arm+"_full"] = added, speed, full
            if speed >= 19:
                flags.add(key)
    evidence.distances(points, sources, starts, ARMS, OUT, DOC)
    pairs = rev.read(DOC/"pairs.csv")
    summary = rev.read(DOC/"separation.csv")
    for r in summary:
        arm = r["arm"]
        needed = list(ARMS) if r["cohort"] == "common" else [arm]
        if r["bin"] != "fixed":
            needed.append("calendar")
        values = [float(p[arm]) for p in pairs if p["bin"] == r["bin"] and all(p[k] for k in needed)]
        assert len(values) == int(r["n"])
        r.update(quartiles(values))
    v.trial.save("separation", summary, DOC)
    v.trial.save("peaks", list(peaks.values()), DOC)
    v.trial.save("flagged", [peaks[k] for k in sorted(flags)], DOC)
    for path in a.r.DEV:
        world = path.stem.removeprefix("full-local-weather-")
        maps(world, a.e.load_world(path)[1], paths[world], starts[world], flags)


def maps(world, grid, paths, starts, flags):
    from .band_evidence_3a2 import land
    rows = [("Controls", ("band", "regional", None))]
    for year in range(3):
        rows.extend([(f"Year {year} · wobble", SOLO), (f"Year {year} · limited", ARMS[-3:])])
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1500 2020" width="1500" height="2020">',
           '<rect width="100%" height="100%" fill="#faf9f5"/>',
           '<style>text{font:17px Arial,sans-serif;fill:#193e4c}</style>',
           f'<defs>{land(grid)}</defs>',
           f'<text x="24" y="36" style="font-size:26px;font-weight:bold">{world}   /   Tracks by birth year</text>',
           '<text x="24" y="66">Orange marks the same flagged storms across panels. Dots mark births. Hover for IDs. Dashed line shows the equator.</text>']
    for i, (label, arms) in enumerate(rows):
        top = 114+i*272
        for j, arm in enumerate(arms):
            if arm is None:
                continue
            left = 24+j*490
            title = ("Band" if j == 0 else "Unlimited 1×") + " · all years" if not i else label+" · "+arm[1:]+"×"
            svg.extend([f'<text x="{left}" y="{top-10}">{title}</text>',
                        f'<svg x="{left}" y="{top}" width="470" height="235" viewBox="0 -90 360 180" overflow="hidden">',
                        '<rect y="-90" width="360" height="180" fill="#dfedf2"/><use href="#land"/>',
                        '<path d="M0 0H360" stroke="#526c78" stroke-width=".8" stroke-dasharray="3 3"/>'])
            for sid in sorted(starts, key=lambda s: (world, s) in flags):
                if starts[sid] < 0 or (i and starts[sid]//t.YEAR != (i-1)//2):
                    continue
                path = paths[arm, sid]
                xs = np.degrees(np.unwrap(np.radians([p[0] for p in path])))+180
                color, width = ("#cd4816", 1.9) if (world, sid) in flags else ("#087576", .85)
                for shift in (-360, 0, 360):
                    if max(xs)+shift < 0 or min(xs)+shift > 360:
                        continue
                    pts = " ".join(f"{x+shift:.2f},{-p[1]:.2f}" for x, p in zip(xs, path))
                    svg.append(f'<g opacity=".88"><title>{sid}</title><polyline points="{pts}" stroke="{color}" stroke-width="{width}" fill="none"/><circle cx="{xs[0]+shift}" cy="{-path[0][1]}" r="1.6" fill="{color}"/></g>')
            svg.append('</svg>')
    (DOC/(world+".svg")).write_text("\n".join(svg+["</svg>"]))


if __name__ == "__main__":
    tracks()
    earth()
    seeds()
    report()
