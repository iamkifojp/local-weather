# SPDX-License-Identifier: GPL-3.0-or-later
"""One registered Path A round. See docs/atmosphere/3a-trades.md."""
from collections import defaultdict
from concurrent.futures import ProcessPoolExecutor
from itertools import combinations
import json
from math import hypot
from time import perf_counter

import numpy as np

from . import review_trades_3a2 as review
from . import variety_evidence_3a2 as evidence
from .limited_3a2 import Trial, a, rev, t, v
from .review_3a2 import gap

OUT, DOC = a.OUT/"trades", a.DOC/"3a2/trades"
OWN = -1401110502
SEEDS = (OWN, *range(1, 21))
ARMS = ("W1", "V", "UV")
save = v.trial.save


def lower(arm, y, u, north):
    if arm == "W1":
        return u, north
    _, north = review.v_ek_rf(y, u, north, .025)
    if arm == "UV":
        u = u - .35*np.minimum(u, 0)*np.cos(np.pi*np.minimum(abs(y), 16)/32)**2
    return u, north


class Trade(Trial):
    def __init__(self, wind, arm, seed):
        super().__init__(wind, "W1", None, None)
        self.variant, self.seed = arm, seed

    def sample(self, lon, lat, tick):
        flow = self.winds(lon, lat, tick)
        lo = lower(self.variant, lat, *flow[:2])
        u, north = self.blend(lo, flow[2:], **self.weights(lat))
        du, dv = self.perturb(lon, lat, tick)
        return flow, (u+du, north+dv)


def simulate(seed):
    worlds = t.calendar()
    rows, audits, repeats = [], [], []
    values = defaultdict(list)
    paths = defaultdict(dict)
    for path in a.r.DEV:
        world = path.stem.removeprefix("full-local-weather-")
        controls = worlds[world]
        surface, wind = t.Surface(path), t.Winds(world)
        fastest = rev.reference_speed(controls)
        ends = defaultdict(dict)
        for arm in ARMS:
            band = Trade(wind, arm, seed)
            if seed == OWN:
                for y in (-20, -12, 0, 12, 20):
                    for tick in (-1, t.YEAR):
                        assert np.max(abs(np.subtract(*[band.sample(x, y, tick)[1] for x in (-180, 180)]))) < 1e-8

            def run(birth):
                return t.integrate(birth, band.winds, surface, .25, 2, rev.PACE, 1., 6,
                                   unrestricted=True, band=band)

            replay = {}
            for sid, control in controls.items():
                x, y, start = control[0]
                key = dict(seed=seed, world=world, arm=arm, id=sid)
                dates = [start] if start < 0 else [start % t.YEAR+i*t.YEAR for i in range(3)]
                for tick in dates:
                    track = run((x, y, tick))
                    last = next(i for i, r in enumerate(track) if r["reason"])
                    cross = next((i for i, r in enumerate(track) if y*r["lat"] < 0), None)
                    peak = max(hypot(r["u"], r["v"]) for r in track[:last+1])
                    point = track[20]["lon"], track[20]["lat"]
                    row = dict(**key, tick=tick, year=tick//t.YEAR, hours=6*last, peak=peak,
                               cross="" if cross is None else 6*cross, alive=last >= 20,
                               lon=point[0], lat=point[1])
                    rows.append(row)
                    if tick >= 0:
                        if last >= 20:
                            ends[sid][arm, tick//t.YEAR] = point
                        if seed == OWN:
                            repeats.append(row)
                    if tick == start:
                        audits.append(rev.inspect(dict(**key, weight="band", speed="physical"),
                                                  track, control, 1., fastest))
                        if seed == OWN:
                            replay[sid] = track
                            paths[world][arm, sid] = [(r["lon"], r["lat"], r["tick"]) for r in track[:last+1]]
            if seed == OWN:
                band = Trade(t.Winds(world), arm, seed)
                for sid in reversed(replay):
                    for r, s in zip(replay[sid], run(controls[sid][0]), strict=True):
                        assert all(r[k] == s[k] or (k == "sea" and np.isnan(r[k]) and np.isnan(s[k])) for k in r)
        for points in ends.values():
            if len(points) == 9:
                for arm in ARMS:
                    values[arm].extend(gap(points[arm, i], points[arm, j]) for i, j in combinations(range(3), 2))
    assert len(rows) == 1291*3 and len(audits) == 441*3
    save(f"paths-{seed}", rows, OUT)
    save(f"audit-{seed}", audits, OUT)
    if seed == OWN:
        save("repeats", repeats, OUT)
        (OUT/"paths.json").write_text(json.dumps({w: [[arm, sid, p] for (arm, sid), p in data.items()]
                                                  for w, data in paths.items()}))
    turns = [dict(seed=seed, **r) for r in rev.summarize(audits)]
    results = []
    for arm in ARMS:
        group = [r for r in rows if r["arm"] == arm]
        crossed = [r for r in group if r["cross"] != ""]
        peak = max(r["peak"] for r in group)
        separation = np.median(values[arm])
        pooled = [r for r in turns if r["arm"] == arm and r["hemisphere"] == "all" and r["world"] != "all"]
        variety = len(pooled) == 3 and all(r["variety"] == True for r in pooled)
        results.append(dict(seed=seed, arm=arm, paths=len(group), crossings=len(crossed),
                            live=sum(r["cross"] <= r["hours"] for r in crossed), peak=peak,
                            pairs=len(values[arm]), median=separation, variety=variety,
                            passed=not crossed and peak < 30-1e-9 and separation >= 4 and variety))
    print(seed, "complete", flush=True)
    return results, turns


def tracks():
    hashes = rev.inputs()
    start = perf_counter()
    OUT.mkdir(exist_ok=True)
    DOC.mkdir(exist_ok=True)
    with ProcessPoolExecutor(6) as pool:
        results, turns = zip(*pool.map(simulate, SEEDS))
    save("seeds", sum(results, []), DOC)
    save("turns", sum(turns, []), DOC)
    (OUT/"manifest.json").write_text(json.dumps(dict(hashes=hashes, seeds=SEEDS, arms=ARMS,
                                                     track_seconds=perf_counter()-start), indent=2))


def earth():
    groups, scores = [], []
    protected = {"Australia 110-<155E", "SW Indian", "NW ≥64 kt"}
    for sample, path in (("original", a.OUT/"pairs.csv"), ("bend", t.OUT/"bend.csv")):
        rows = rev.read(path)
        y = np.array([float(r["lat"]) for r in rows])
        north = np.array([Trial.weights(lat)["w_north"] for lat in y])

        def field(prefix):
            return np.array([[float(r[prefix+c]) for r in rows] for c in "uv"])

        lo, hi, obs = field("model850_"), field("model250_"), field("")
        errors = {}
        for arm in ARMS:
            low = lower(arm, y, *lo)
            errors[arm] = np.array(Trial.blend(low, hi, .25, north))+2*a.drift(y)-obs
        bins = defaultdict(list)
        for i, r in enumerate(rows):
            labels = {r["basin"], review.split_basin(r)}
            if r["basin"] == "NW Pacific" and float(r["kt"]) >= 64:
                labels.add("NW ≥64 kt")
            for label in sorted(labels):
                bins[label, *(r[k] for k in review.KEYS)].append(i)
        pools = defaultdict(list)
        for (basin, split, season, lat, strength), ids in bins.items():
            storms = len({rows[i]["sid"] for i in ids})
            if len(ids) < 10 or storms < 3:
                continue
            values = {k: hypot(*e[:, ids].mean(axis=1)) for k, e in errors.items()}
            group = dict(sample=sample, basin=basin, split=split, season=season, lat=lat,
                         strength=strength, n=len(ids), storms=storms, **values)
            groups.append(group)
            for period in ("all", season):
                pools[split, basin, period].append(group)
        for (split, basin, season), pool in sorted(pools.items()):
            n = sum(r["n"] for r in pool)
            values = {k: sum(r[k]*r["n"] for r in pool)/n for k in ARMS}
            gate = sample == "original" and basin in protected and season == "all"
            scores.append(dict(sample=sample, split=split, basin=basin, season=season, n=n,
                               **values, protected=gate, **{k+"_delta": values[k]-values["W1"] for k in ARMS[1:]}))
    assert sum(r["protected"] for r in scores) == 6
    save("groups", groups, OUT)
    save("scores", scores, DOC)
    combined = []
    for split in ("even", "odd"):
        pool = [r for r in scores if r["split"] == split and r["season"] == "all" and r["basin"] in a.BASINS]
        assert len(pool) == 12
        combined.append(dict(split=split, **{k: np.mean([r[k] for r in pool]) for k in ARMS}))
    save("combined", combined, DOC)


def maps(world, grid, paths, starts, flagged):
    from .band_evidence_3a2 import land
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1500 930" width="1500" height="930">',
           '<rect width="100%" height="100%" fill="#faf9f5"/>',
           '<style>text{font:17px Arial,sans-serif;fill:#193e4c}</style>',
           f'<defs>{land(grid)}</defs>',
           f'<text x="24" y="37" style="font-size:26px;font-weight:bold">{world}   /   Trade winds · world seed</text>',
           '<text x="24" y="66">Orange identifies births that crossed on any repeat. These panels show their actual dates. Dots mark births. Dashed line marks the equator.</text>']
    for year in range(3):
        top = 115+year*278
        for j, arm in enumerate(ARMS):
            left = 24+490*j
            label = ("W1 control", "V · north–south", "UV · both components")[j]
            svg.extend([f'<text x="{left}" y="{top-10}">Year {year}   /   {label}</text>',
                        f'<svg x="{left}" y="{top}" width="470" height="235" viewBox="0 -90 360 180" overflow="hidden">',
                        '<rect y="-90" width="360" height="180" fill="#dfedf2"/><use href="#land"/>',
                        '<path d="M0 0H360" stroke="#526c78" stroke-width=".8" stroke-dasharray="3 3"/>'])
            for sid in sorted(starts, key=lambda s: (world, s) in flagged):
                if starts[sid]//t.YEAR != year:
                    continue
                path = paths[arm, sid]
                xs = np.degrees(np.unwrap(np.radians([p[0] for p in path])))+180
                color, width = ("#cd4816", 1.9) if (world, sid) in flagged else ("#087576", .85)
                for shift in (-360, 0, 360):
                    if max(xs)+shift < 0 or min(xs)+shift > 360:
                        continue
                    pts = " ".join(f"{x+shift:.2f},{-p[1]:.2f}" for x, p in zip(xs, path))
                    svg.append(f'<g opacity=".88"><title>{sid}</title><polyline points="{pts}" stroke="{color}" stroke-width="{width}" fill="none"/><circle cx="{xs[0]+shift}" cy="{-path[0][1]}" r="1.6" fill="{color}"/></g>')
            svg.append('</svg>')
    (DOC/(world+".svg")).write_text("\n".join(svg+["</svg>"]))


def report():
    start = perf_counter()
    earth()
    crossings = [r for seed in SEEDS for r in rev.read(OUT/f"paths-{seed}.csv") if r["cross"]]
    if crossings:
        save("crossings", crossings, DOC)
    flags = {(r["world"], r["id"]) for r in crossings}
    sources, starts = defaultdict(dict), defaultdict(dict)
    for r in rev.read(a.OUT/"calendar.csv"):
        sources[r["world"]][r["id"]] = r["source"]
        starts[r["world"]][r["id"]] = int(r["start"])
    points = {arm: {} for arm in ("calendar", *ARMS)}
    worlds = t.calendar()
    tracks_by_world = json.loads((OUT/"paths.json").read_text())
    for path in a.r.DEV:
        world = path.stem.removeprefix("full-local-weather-")
        paths = {(arm, sid): p for arm, sid, p in tracks_by_world[world]}
        for sid, control in worlds[world].items():
            points["calendar"][world, sid] = evidence.position(control, 120)
            for arm in ARMS:
                points[arm][world, sid] = evidence.position(paths[arm, sid], 120)
        maps(world, a.e.load_world(path)[1], paths, starts[world], flags)
    evidence.distances(points, sources, starts, ARMS, OUT, DOC)
    manifest = OUT/"manifest.json"
    manifest.write_text(json.dumps(dict(json.loads(manifest.read_text()), report_seconds=perf_counter()-start), indent=2))


if __name__ == "__main__":
    tracks()
    report()
