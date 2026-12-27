# SPDX-License-Identifier: GPL-3.0-or-later
"""Paired steering scores, including the latitudes outside the 3A-1 boxes."""
from collections import defaultdict
import csv
import json
from time import perf_counter

import numpy as np

from . import run_3a as a

OUT = a.OUT / "tracks"
WEIGHTS = {k: a.WEIGHTS[k] for k in ("1/4", "3/8", "5/12")}


def save(name, rows):
    with (OUT / (name + ".csv")).open("w") as f:
        writer = csv.DictWriter(f, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def bend():
    boxes = {k: (left, right, *((20, 35) if low > 0 else (-35, -20)), days)
             for k, (left, right, low, high, days) in a.BASINS.items()}
    rows = list(a.pairs(boxes))
    data, cache, _ = a.p.load_verified_1b_cache()
    ref = a.p.load_reference()
    grid = a.p.build_earth_inputs(data, cache, ref)[0]
    model = a.fields(grid)
    era = a.reference(grid, ref)
    levels = (("model850", model[0]), ("model250", model[1]),
              ("era850", era[0]), ("era250", era[1]), ("era600", era[2]))
    for i, season in enumerate(a.e.SEASON):
        subset = [r for r in rows if r["season"] == season]
        lat, lon = np.array([(r["lat"], r["lon"]) for r in subset]).T
        for r in subset:
            r["lat_bin"] = "20-25" if abs(r["lat"]) < 25 else "25-30" if abs(r["lat"]) < 30 else "30-35"
        for level, field in levels:
            for axis, component in zip("uv", field[i]):
                values = a.interpolate(component, grid.lat_centers, grid.lon_centers, lat, lon)
                for row, value in zip(subset, values):
                    row[level+"_"+axis] = value
    save("bend", rows)
    return rows


def bend_diagnostics(rows, original_keys, writer=save):
    """Diagnostic equal-basin scores for bend (20-35°) and non-overlapping 25-35°."""
    keys = ("split", "basin", "season", "lat_bin", "intensity")
    summary = []
    subsets = (("bend_20_35", rows),
               ("bend_25_35", [r for r in rows if r["lat_bin"] != "20-25"
                               and (r["sid"], r["date"]) not in original_keys]))
    for sample, sub in subsets:
        groups = defaultdict(list)
        for j, row in enumerate(sub):
            groups[tuple(row[k] for k in keys)].append(j)
        lat = np.array([float(r["lat"]) for r in sub])
        obs = np.array([[float(r[c]) for r in sub] for c in "uv"])
        fields = {name: np.array([[float(r[name+"_"+c]) for r in sub] for c in "uv"])
                  for name in ("model850", "model250", "era850", "era250", "era600")}
        configs = []
        for src in ("model", "era"):
            lo, hi = fields[src+"850"], fields[src+"250"]
            for label, w in WEIGHTS.items():
                configs.append((src, label, lo + w*(hi-lo)))
        configs.append(("era", "600", fields["era600"]))
        for src, label, base in configs:
            for d in range(3):
                pred = base + d*a.drift(lat)
                bins = defaultdict(list)
                for group, ids in sorted(groups.items()):
                    x, y = pred[:, ids].mean(axis=1), obs[:, ids].mean(axis=1)
                    sx, sy = np.linalg.norm(x), np.linalg.norm(y)
                    count = len({sub[j]["sid"] for j in ids})
                    if len(ids) >= 10 and count >= 3:
                        bins[group[:2]].append(dict(n=len(ids), vector=np.linalg.norm(x-y),
                                                    speed=abs(sx-sy), bias=sx-sy,
                                                    angle=a.heading(x, y) if min(sx, sy) >= 1 else ""))
                for split in ("even", "odd"):
                    pooled = []
                    for basin in a.BASINS:
                        entries = bins[split, basin]
                        if entries:
                            pooled.append(dict(n=sum(r["n"] for r in entries), **a.metrics(entries)))
                    summary.append(dict(sample=sample, source=src, weight=label, drift=d,
                                        split=split, basins=len(pooled), **a.metrics(pooled, equal=True)))
    writer("bend_diagnostics", summary)
    return summary


def score(sample, rows, *, adjustment=None, drifts=range(3), bands=None):
    groups = defaultdict(list)
    keys = ("split", "basin", "season", "lat_bin", "intensity")
    for j, row in enumerate(rows):
        groups[tuple(row[k] for k in keys)].append(j)
    lat = np.array([float(r["lat"]) for r in rows])
    obs, lo, hi = [np.array([[float(r[p+c]) for r in rows] for c in "uv"])
                   for p in ("", "model850_", "model250_")]
    detail, basins, scores = [], [], []
    if bands is None:
        bands = {label: lo + w*(hi-lo) for label, w in WEIGHTS.items()}
    for label, wind in bands.items():
        for d in drifts:
            config = dict(sample=sample, weight=label, drift=d)
            pred = wind + d*a.drift(lat)
            if adjustment is not None:
                pred += adjustment(WEIGHTS[label], lo, hi)
            bins = defaultdict(list)
            for group, ids in sorted(groups.items()):
                x, y = pred[:, ids].mean(axis=1), obs[:, ids].mean(axis=1)
                sx, sy = np.linalg.norm(x), np.linalg.norm(y)
                count = len({rows[j]["sid"] for j in ids})
                row = dict(**config, **dict(zip(keys, group)), n=len(ids), storms=count,
                           eligible=len(ids) >= 10 and count >= 3, u=x[0], v=x[1], obs_u=y[0], obs_v=y[1],
                           vector=np.linalg.norm(x-y), speed=abs(sx-sy), bias=sx-sy,
                           angle=a.heading(x, y) if min(sx, sy) >= 1 else "")
                detail.append(row)
                if row["eligible"]:
                    bins[group[:3]].append(row)
                    bins[(*group[:2], "all")].append(row)
            for split in ("even", "odd"):
                pooled = []
                for basin in a.BASINS:
                    for season in (*a.e.SEASON, "all"):
                        entries = bins[split, basin, season]
                        m = a.metrics(entries)
                        flag = "" if not entries else m["vector"] > 2 or (m["angle"] or 0) > 45
                        b = dict(**config, split=split, basin=basin, season=season,
                                 n=sum(r["n"] for r in entries), **m, miss=flag)
                        basins.append(b)
                        if entries and season == "all":
                            pooled.append(b)
                scores.append(dict(**config, split=split, basins=len(pooled), **a.metrics(pooled, equal=True)))
    return detail, basins, scores


def main():
    start = perf_counter()
    OUT.mkdir(parents=True, exist_ok=True)
    hashes = {path: digest for digest, path in
              (line.split() for line in (a.DOC/"3a-inputs.txt").read_text().splitlines())}
    hashes.update({str(a.OUT/"pairs.csv"): "dfd976d5eb75f8df2d0585e8d21a7ed7b50ddb0db5021a9c8044a1bb383ddf00",
                   str(a.OUT/"calendar.csv"): "a59c84fab410be128ee392ff758deb6452ec8685f0525f8eedfd5d3d26a36ff8"})
    for path, digest in hashes.items():
        if a.p.compute_sha256(a.Path(path)) != digest:
            raise ValueError(path)
    with (a.OUT/"pairs.csv").open() as f:
        pairs = list(csv.DictReader(f))
        original = score("original", pairs)
    bend_rows = bend()
    extended = score("bend", bend_rows)
    bend_diagnostics(bend_rows, {(r["sid"], r["date"]) for r in pairs})
    for name, x, y in zip(("groups", "basins", "scores"), original, extended):
        save(name, x+y)
    rank = []
    for x, y in zip(original[-1], extended[-1]):
        rank.append(dict(weight=x["weight"], drift=x["drift"], split=x["split"],
                         original=x["vector"], bend=y["vector"], mean=(x["vector"]+y["vector"])/2))
    save("rank", rank)
    best = min((r for r in rank if r["split"] == "even"), key=lambda r: r["mean"])
    print(best, flush=True)
    for path in a.r.DEV:
        _, grid, _ = a.e.load_world(path)
        name = path.stem.removeprefix("full-local-weather-")
        lo, hi = a.fields(grid)
        np.savez(OUT/(name+".npz"), lo=lo, hi=hi, lat=grid.lat_centers, lon=grid.lon_centers)
        drift = a.drift(grid.lat_centers[:, None])*best["drift"]
        panels = []
        for i, season in enumerate(a.e.SEASON):
            for label, w in WEIGHTS.items():
                u, v = lo[i]+w*(hi[i]-lo[i])+drift
                panels.append(a.e._render_panel(np.hypot(u, v), grid.land_frac, 0, 12, a.e.CMAP_SPEED,
                                                f"{season} | {label}", "m/s", u=u, v=v, arrow_ref_speed=6))
        a.e._compose_grid(panels, 3, f"3A-2   /   {name}   /   seasonal steering",
                          f"Drift {best['drift']} m/s. Colour saturates at 12 m/s.", OUT/(name+".png"))
    (OUT/"motion.json").write_text(json.dumps(dict(best=best, hashes=hashes, seconds=perf_counter()-start), indent=2))


if __name__ == "__main__":
    main()
