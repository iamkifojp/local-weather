# SPDX-License-Identifier: GPL-3.0-or-later
"""One registered smooth latitude blend. Compare paired tracks and observed motion."""
import csv
import gzip
import json
from math import cos, pi
from time import perf_counter

import numpy as np

from . import revision_3a2 as rev

t, a = rev.t, rev.a
OUT = a.OUT/"latitude"


def weight(y):
    x = min(1., max(0., (abs(y)-10)/10))
    return .375+.125*cos(pi*x)


def correction(flow, x, y, tick, baseline):
    u, v, upper_u, upper_v = flow
    dw = weight(y)-baseline
    return dw*(upper_u-u), dw*(upper_v-v)


def save(name, rows, out=OUT):
    with (out/(name+".csv")).open("w") as out:
        writer = csv.DictWriter(out, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def bands(rows):
    def field(name):
        return np.array([[float(r[name+"_"+axis]) for r in rows] for axis in "uv"])

    weights = dict(t.WEIGHTS, latitude=np.array([weight(float(r["lat"])) for r in rows]))
    result = {}
    for source in ("model", "era"):
        lo, hi = field(source+"850"), field(source+"250")
        for label, w in weights.items():
            result[source+"_"+label] = lo+w*(hi-lo)
    result["era_600"] = field("era600")
    return result


def observations(out=OUT, predict=bands):
    pairs, bend = rev.read(a.OUT/"pairs.csv"), rev.read(t.OUT/"bend.csv")
    keys = {(r["sid"], r["date"]) for r in pairs}
    samples = {
        "original": pairs,
        "low": [r for r in pairs if 5 <= abs(float(r["lat"])) < 10],
        "transition": [r for r in pairs if 10 <= abs(float(r["lat"])) < 20],
        "bend": bend,
        "outer": [r for r in bend if abs(float(r["lat"])) >= 25 and (r["sid"], r["date"]) not in keys],
        "NW_typhoon": [r for r in pairs if r["basin"] == "NW Pacific" and float(r["kt"]) >= 64],
    }
    groups, basins, scores, coverage = [], [], [], []
    for sample, rows in samples.items():
        detail, regional, summary = rev.motion.score(sample, rows, drifts=(2,), bands=predict(rows))
        groups.extend(detail)
        basins.extend(regional)
        scores.extend(summary)
        for split in ("even", "odd"):
            subset = [r for r in rows if r["split"] == split]
            eligible = sum(r["n"] for r in regional if r["weight"] == "model_latitude"
                           and r["season"] == "all" and r["split"] == split)
            coverage.append(dict(sample=sample, split=split, pairs=len(subset),
                                 storms=len({r["sid"] for r in subset}), scored_pairs=eligible))
    save("groups", groups, out)
    save("basins", basins, out)
    save("scores", scores, out)
    save("coverage", coverage, out)
    old = rev.read(a.DOC/"3a2/revision/scores.csv")
    lookup = {(r["sample"], r["split"], r["weight"]): r["vector"] for r in scores}
    for r in old:
        if r["arm"] == "base":
            assert abs(float(r["vector"])-lookup[r["sample"], r["split"], "model_"+r["weight"]]) < 1e-10
    for split in ("even", "odd"):
        assert lookup["bend", split, "model_latitude"] == lookup["bend", split, "model_1/4"]


def generated(out_dir=OUT, band_factory=None):
    arm = "band" if band_factory else "latitude"
    worlds = t.calendar()
    checks = []
    with gzip.open(out_dir/"tracks.csv.gz", "wt", compresslevel=1) as out:
        writer = None
        for path in a.r.DEV:
            name = path.stem.removeprefix("full-local-weather-")
            controls = worlds[name]
            fastest = rev.reference_speed(controls)
            surface, wind = t.Surface(path), t.Winds(name)
            shared = band_factory(wind) if band_factory else None
            for y in (-20., -15., -10., 0., 10., 15., 20.):
                if shared:
                    left = shared.sample(-180, y, -1)[1]
                    right = shared.sample(180, y, t.YEAR-1)[1]
                    assert np.max(abs(np.subtract(left, right))) < 1e-8
                left = t.steering(wind(-180, y, -1), y, weight(y), 2)
                right = t.steering(wind(180, y, t.YEAR-1), y, weight(y), 2)
                assert np.max(abs(np.subtract(left, right))) < 1e-8
            for speed, scale in rev.SPEEDS.items():
                def run(sid, fields, dt, band):
                    return t.integrate(controls[sid][0], fields, surface, .25, 2, rev.PACE,
                                       scale, dt, correction=None if band else correction, unrestricted=True, band=band)

                replay = {}
                for sid, control in controls.items():
                    key = dict(world=name, arm=arm, weight=arm, speed=speed, id=sid)
                    track = replay[sid] = run(sid, wind, 6, shared)
                    check = rev.inspect(key, track, control, scale, fastest)
                    coarse = run(sid, wind, 12, shared)
                    stop = next(i for i, r in enumerate(coarse) if r["reason"])
                    check["separation"] = max(t.distance(r, s) for r, s in
                                              zip(track[:check["hours"]//6+1:2], coarse[:stop+1]))
                    check["coast"] = any(r["land"] > 0 for r in track[:check["hours"]//6+1])
                    check["min_abs_lat"] = min(abs(r["lat"]) for r in track)
                    if shared:
                        check["initial_u"] = track[0]["u"]
                    checks.append(check)
                    if writer is None:
                        writer = csv.DictWriter(out, fieldnames=[*key, "active", *([] if shared else ["w"]), *track[0]])
                        writer.writeheader()
                    for i, row in enumerate(track):
                        extra = {} if shared else {"w": weight(row["lat"])}
                        writer.writerow(dict(**key, active=i*6 <= check["hours"], **extra, **row))
                cold = t.Winds(name)
                cold_band = band_factory(cold) if band_factory else None
                for sid in reversed(replay):
                    for r, s in zip(replay[sid], run(sid, cold, 6, cold_band), strict=True):
                        assert all(r[k] == s[k] or (k == "sea" and np.isnan(r[k]) and np.isnan(s[k]))
                                   for k in r)
    save("audit", checks, out_dir)
    summary = rev.summarize(checks)
    save("summary", summary, out_dir)
    flags = ("free_crossing", "new_crossing", "invalid", "jump", "land_gain", "oscillation")
    return dict(failures={k: sum(bool(r[k]) for r in checks) for k in flags},
                variety_misses=[(r["world"], r["speed"]) for r in summary
                                if r["hemisphere"] == "all" and r["world"] != "all" and r["variety"] != True])


def main():
    start = perf_counter()
    OUT.mkdir(exist_ok=True)
    for y, w in ((0, .5), (10, .5), (15, .375), (20, .25), (90, .25)):
        assert all(abs(weight(z)-w) < 1e-12 for z in (y, -y))
    hashes = rev.inputs()
    observations()
    results = generated()
    print(results)
    results.update(hashes=hashes, seconds=perf_counter()-start)
    (OUT/"manifest.json").write_text(json.dumps(results, indent=2))


if __name__ == "__main__":
    main()
