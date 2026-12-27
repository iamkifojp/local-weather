# SPDX-License-Identifier: GPL-3.0-or-later
"""Registered offline 3A-1 control and seasonal steering scorecards."""
from collections import defaultdict
import csv
from datetime import datetime, timedelta
from itertools import pairwise, groupby
import json
from pathlib import Path
import subprocess
from time import perf_counter

import numpy as np
from numcodecs import Blosc

from .run_1c import interpolate
from .run_1u2 import BASINS, e, p, r, wind

OUT = Path(".local/atmosphere/3a")
REF = OUT.parent / "reference"
DOC = Path("docs/atmosphere")
WEIGHTS = {"0": 0, "1/8": .125, "1/4": .25, "3/8": .375, "5/12": 5/12, "1/2": .5}
DOTNET = "/opt/homebrew/opt/dotnet@10/bin/dotnet"


def save(name, rows):
    with (OUT / (name + ".csv")).open("w") as f:
        writer = csv.DictWriter(f, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def displacement(x, y, xx, yy):
    """Angular distance and initial heading resolved east and north."""
    dx, a, b = np.radians([(xx - x + 180) % 360 - 180, y, yy])
    u = np.cos(b) * np.sin(dx)
    v = np.cos(a)*np.sin(b) - np.sin(a)*np.cos(b)*np.cos(dx)
    dot = np.sin(a)*np.sin(b) + np.cos(a)*np.cos(b)*np.cos(dx)
    return np.arctan2(np.hypot(u, v), dot), np.arctan2(v, u)


def control():
    dll = "tools/atmosphere/reference_3a/bin/Release/net10.0/Reference.dll"
    with (OUT / "calendar.csv").open("w") as f, (OUT / "rates.txt").open("w") as log:
        subprocess.run([DOTNET, dll, *r.DEV], stdout=f, stderr=log, check=True)
    if abs(np.degrees(displacement(179, 0, -179, 0)[0]) - 2) > 1e-6:
        raise ValueError("Longitude wrap")
    speeds, spread = [], []
    with (OUT / "calendar.csv").open() as f:
        for world, rows in groupby(csv.DictReader(f), lambda x: x["world"]):
            west, turn, steps = [], [], []
            flags = prior = tails = 0
            for _, track in groupby(rows, lambda x: x["id"]):
                a = np.array([[float(x[k]) for k in ("tick", "lon", "lat", "residual")]
                              + [x["flag"] == "True", int(x["end"])] for x in track])
                flags += int(a[:, 4].sum())
                if a[0, 0] < 0:
                    prior += 1
                else:
                    tails += int(a[0, 5] > 10800000)
                    dx = (a[0, 1] - a[:, 1] + 180) % 360 - 180
                    west.append(dx.max())
                    turn.append(abs(a[dx.argmax(), 2]))
                for first, last in pairwise(a):
                    if 0 <= first[0] < 10800000:
                        arc, _ = displacement(*first[1:3], *last[1:3])
                        steps.append((abs(first[2]), np.degrees(arc)/6))
            lat, speed = np.array(steps).T
            for lo, hi in [(0, 10), (10, 15), (15, 20), (20, 25), (25, 30), (30, 40), (40, 90), (10, 25)]:
                sample = speed[(lat >= lo) & (lat < hi)]
                if sample.size:
                    speeds.append(dict(world=world, lat=f"{lo}-{hi}", steps=len(sample),
                                       **quantiles("deg_h", sample)))
            spread.append(dict(world=world, births=len(west), prior=prior, tails=tails, flags=flags,
                               **quantiles("west", west), **quantiles("westmost_lat", turn)))
    save("speed", speeds)
    save("spread", spread)


def quantiles(key, data):
    return {f"{key}_{q}": np.percentile(data, q) for q in (10, 50, 90)}


def reference(grid, ref):
    src = OUT.parent / "1c/era5"
    meta = json.loads((src / "zmetadata.json").read_text())["metadata"]

    def decode(path, name):
        m = meta[name + "/.zarray"]
        return np.frombuffer(Blosc().decode(path.read_bytes()), m["dtype"]).reshape(m["chunks"])

    lat, lon, level = [decode(src / (k + "__0"), k) for k in ("latitude", "longitude", "level")]
    if level[8] != 600 or not np.array_equal(np.sort(lat), ref[1]) or not np.array_equal(np.sort(lon), ref[2]):
        raise ValueError("ERA5 axes")
    month = np.repeat(np.arange(12), ref[3])
    for c in "uv":
        key = c + "_component_of_wind"
        chunk = decode(REF / "era5-midlevel" / (key + "__0.0.2.0.0"), key)
        daily = chunk[:, :, 2].mean(axis=0, dtype=float)
        monthly = np.stack([daily[month == m].mean(axis=0) for m in range(12)])
        ref[0][c + "600"] = monthly[:, lon.argsort()][:, :, lat.argsort()].transpose(0, 2, 1)
    obs = p.reference_fields(ref, grid)
    return np.array([[[obs[k][c + level] for c in "uv"] for k in e.DAYS]
                     for level in ("850", "250", "600")])


def fields(grid):
    base = e.frozen(grid)
    states = [r.up.apply(grid, base[k], r.up.OPTIONS["FZ"]) for k in e.DAYS]
    return np.array([[wind(s, layer) for s in states] for layer in ("lower", "upper")])


def heading(a, b):
    return np.degrees(abs(np.arctan2(a[0]*b[1] - a[1]*b[0], (a*b).sum(axis=0))))


def wind_card(grid, model, era):
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    rows = []
    for basin, box in BASINS.items():
        mask = (grid.land_frac <= .5) & p.region_mask(lat, lon, box[:4])
        area = np.cos(np.radians(lat[mask]))
        for i, season in enumerate(e.SEASON):
            for label, w in WEIGHTS.items():
                a = ((1-w)*model[0, i] + w*model[1, i])[:, mask]
                for target, field in (("matched", (1-w)*era[0, i] + w*era[1, i]), ("600", era[2, i])):
                    b = field[:, mask]
                    sa, sb = np.hypot(*a), np.hypot(*b)
                    angle = heading(a, b)
                    both = area * (sa >= 1) * (sb >= 1)

                    def mean(x, weights=area):
                        return np.average(x, weights=weights) if weights.sum() else ""

                    rows.append(dict(basin=basin, season=season, band="F"+label, target=target,
                                     cells=len(area), vector=mean(np.hypot(*(a-b))), speed=mean(abs(sa-sb)),
                                     bias=mean(sa-sb), calm=mean(sa < 1), ref_calm=mean(sb < 1),
                                     joint=both.sum()/area.sum(), angle=mean(angle, both),
                                     within45=mean(angle <= 45, both), opposed=mean(angle > 90, both)))
    save("wind", rows)


def pairs(boxes=BASINS):
    """Match exact six-hour fixes even where intermediate three-hour rows exist."""
    prior = {}
    with next((REF / "ibtracs").glob("*.csv")).open() as f:
        reader = csv.reader(f)
        next(reader)
        next(reader)
        for row in reader:
            sid, stamp = row[0], row[6]
            if not ("1990" <= stamp[:4] <= "2019" and stamp[11:] in
                    ("00:00:00", "06:00:00", "12:00:00", "18:00:00")
                    and row[13].strip() == "main" and row[7].strip() == "TS"):
                continue
            t = datetime.fromisoformat(stamp)
            y, x = map(float, row[8:10])
            old = prior.get(sid)
            prior[sid] = (t, x, y, row[23].strip(), row[14].strip())
            if not old:
                continue
            date, lon, lat, knots, coast = old
            if t-date != timedelta(hours=6) or not knots or not coast or float(coast) <= 0:
                continue
            for basin, (left, right, low, high, _) in boxes.items():
                if low <= lat <= high and (lon-left) % 360 <= right-left:
                    arc, angle = displacement(lon, lat, x, y)
                    speed = arc * 6371000 / 21600
                    yield dict(sid=sid, date=str(date), split="odd" if date.year % 2 else "even",
                               basin=basin, season=e.SEASON[(date.month//3-1) % 4],
                               lat_bin="low" if abs(lat) < 15 else "high",
                               intensity="weak" if float(knots) < 34 else "storm" if float(knots) < 64 else "strong",
                               lon=lon, lat=lat, kt=float(knots), u=speed*np.cos(angle), v=speed*np.sin(angle))


def drift(lat):
    return np.array([-.6*np.ones_like(lat), .8*np.sign(lat)]) * np.tanh(abs(lat)/5)


def motion(grid, model, era):
    samples = list(pairs())
    groups = defaultdict(list)
    keys = ("split", "basin", "season", "lat_bin", "intensity")
    for j, row in enumerate(samples):
        groups[tuple(row[k] for k in keys)].append(j)
    lat, lon, kt, u, v = np.array([[s[k] for s in samples] for k in ("lat", "lon", "kt", "u", "v")])
    season = np.array([e.SEASON.index(s["season"]) for s in samples])
    sampled = np.empty((5, 2, len(samples)))
    for i in range(4):
        pick = season == i
        for j, field in enumerate(np.concatenate((model, era))):
            for axis in range(2):
                sampled[j, axis, pick] = interpolate(field[i, axis], grid.lat_centers, grid.lon_centers,
                                                     lat[pick], lon[pick])
    for row, values in zip(samples, sampled.transpose(2, 0, 1)):
        for level, vector in zip(("model850", "model250", "era850", "era250", "era600"), values):
            row.update(zip((level+"_u", level+"_v"), vector))
    save("pairs", samples)

    predictions = {}
    for src, (lower, upper) in (("model", sampled[:2]), ("era", sampled[2:4])):
        for label, w in WEIGHTS.items():
            predictions[src, "F"+label] = lower + w*(upper-lower)
            if w > .125:
                weight = .125 + (w-.125)*np.clip((kt-34)/30, 0, 1)
                predictions[src, "R"+label] = lower + weight*(upper-lower)
    predictions["era", "600"] = sampled[4]
    rows = []
    for (src, band), pred in predictions.items():
        moving = pred + drift(lat)
        for group, ids in sorted(groups.items()):
            a = moving[:, ids].mean(axis=1)
            b = np.array([u[ids].mean(), v[ids].mean()])
            sa, sb = np.hypot(*a), np.hypot(*b)
            storms = len({samples[j]["sid"] for j in ids})
            rows.append(dict(source=src, band=band, **dict(zip(keys, group)), n=len(ids), storms=storms,
                             eligible=len(ids) >= 10 and storms >= 3, u=a[0], v=a[1], obs_u=b[0], obs_v=b[1],
                             vector=np.linalg.norm(a-b), speed=abs(sa-sb), bias=sa-sb,
                             angle=heading(a, b) if min(sa, sb) >= 1 else ""))
    save("groups", rows)
    summary = []
    for cols in [("source", "band", "split", "basin", "season"), ("source", "band", "split", "basin")]:
        bins = defaultdict(list)
        for row in rows:
            if row["eligible"]:
                bins[tuple(row[k] for k in cols)].append(row)
        for key, entries in bins.items():
            summary.append(dict(**dict(zip(cols, key)), **({} if "season" in cols else {"season": "all"}),
                                groups=len(entries), n=sum(x["n"] for x in entries), **metrics(entries)))
    save("basins", summary)
    scores = []
    for src, band in predictions:
        for split in ("even", "odd"):
            subset = [x for x in summary if (x["source"], x["band"], x["split"], x["season"]) ==
                      (src, band, split, "all")]
            if len(subset) != len(BASINS):
                raise ValueError("Missing basin")
            scores.append(dict(source=src, band=band, split=split, **metrics(subset, equal=True)))
    save("scores", scores)


def metrics(rows, equal=False):
    result = {}
    for k in ("vector", "speed", "bias", "angle"):
        valid = [x for x in rows if x[k] != ""]
        result[k] = np.average([x[k] for x in valid], weights=[1 if equal else x["n"] for x in valid]) if valid else ""
    return result


def maps(name, grid, data):
    panels = []
    for i, season in enumerate(e.SEASON):
        for label, field in data.items():
            a = field[i]
            panels.append(e._render_panel(np.hypot(*a), grid.land_frac, 0, 12, e.CMAP_SPEED,
                                          f"{season} | {label}", "m/s", u=a[0], v=a[1], arrow_ref_speed=6))
    e._compose_grid(panels, len(data), f"3A-1   /   {name}   /   seasonal steering",
                    "Northern seasons. Fixed mixes include drift. Colour saturates at 12 m/s.",
                    OUT / (name + ".png"))


def error_map(grid):
    """Plot the eligible odd-year aggregates on the same Earth grid as the wind card."""
    from PIL import Image, ImageDraw
    from .render import _load_font

    with (OUT / "basins.csv").open() as f:
        scores = {(x["season"], x["basin"]): float(x["vector"]) for x in csv.DictReader(f)
                  if x["source"] == "model" and x["band"] == "F3/8" and x["split"] == "odd"}
    image = Image.new("RGB", (1300, 950), "#faf9f6")
    draw = ImageDraw.Draw(image)
    ink = "#193247"
    draw.text((38, 20), "Storm motion error   /   Fixed 3/8", font=_load_font(30), fill=ink)
    draw.text((40, 64), "Odd years, 1991–2019     •     Mean vector error in m/s     •     Orange above 2     •     Dash for sparse data",
              font=_load_font(17), fill=ink)
    for i, season in enumerate(e.SEASON):
        y = 141 + i * 202
        draw.text((40, y-40), season, font=_load_font(20), fill=ink)
        draw.rectangle((40, y, 1260, y+155), fill="#e6eef0")

        def point(lon, lat):
            return 40 + (lon-25) % 360 * 1220/320, y + (31-lat)*2.5

        for a, b in zip(*np.where(grid.land_frac > .5)):
            lon, lat = grid.lon_centers[b], grid.lat_centers[a]
            if (lon-25) % 360 < 320 and abs(lat) <= 30:
                x0, y0 = point(lon-1.25, lat+1.25)
                draw.rectangle((x0, y0, x0+9.54, y0+6.25), fill="#bdcabc")
        for basin, (left, right, low, high, _) in BASINS.items():
            x0, y0 = point(left, high)
            x1, y1 = point(right, low)
            error = scores.get((season, basin))
            color = "#77818b" if error is None else "#b64d20" if error > 2 else "#136b71"
            draw.rectangle((x0, y0, x1, y1), fill=color)
            draw.text(((x0+x1)/2, (y0+y1)/2), "–" if error is None else f"{error:.2f}",
                      font=_load_font(18), anchor="mm", fill="white")
            draw.text(((x0+x1)/2, y0-10 if low > 0 else y1+10), basin,
                      font=_load_font(13), anchor="mm", fill=ink)
    draw.text((40, 914), "IBTrACS v04r01   /   Tropical offshore starts   /   Each box shows a seasonal aggregate, not local grid errors.",
              font=_load_font(15), fill=ink)
    image.save(OUT / "motion.png")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    start = perf_counter()
    inputs = {}
    for line in (DOC / "3a-inputs.txt").read_text().splitlines():
        digest, path = line.split()
        if p.compute_sha256(Path(path)) != digest:
            raise ValueError(path)
        inputs[path] = digest
    control()
    times = {"audit_control": perf_counter()-start}
    print("Calendar complete", flush=True)
    data, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid = p.build_earth_inputs(data, cache, ref)[0]
    era = reference(grid, ref)
    model = fields(grid)
    wind_card(grid, model, era)
    motion(grid, model, era)
    error_map(grid)
    times["earth_cumulative"] = perf_counter()-start
    for path in [None, *r.DEV]:
        name = "Earth"
        if path:
            _, grid, audit = e.load_world(path)
            name = path.stem.removeprefix("full-local-weather-")
            (OUT / (name+".json")).write_text(json.dumps(audit, indent=2))
            model = fields(grid)
        common = drift(grid.lat_centers[:, None])
        panels = {"Model "+label: model[0]+w*(model[1]-model[0])+common
                  for label, w in WEIGHTS.items() if label in ("1/8", "5/12")}
        if not path:
            panels["ERA5 600 hPa"] = era[2]+common
        maps(name, grid, panels)
        print(name, flush=True)
    files = [Path(__file__), *Path("tools/atmosphere/reference_3a").glob("*.*"),
             *Path("src/Climate").glob("*.cs"), *(f for f in OUT.iterdir() if f.name != "manifest.json")]
    times["total"] = perf_counter()-start
    (OUT / "manifest.json").write_text(json.dumps(dict(inputs=inputs, seconds=times,
        hashes={str(f): p.compute_sha256(f) for f in files if f.is_file()}), indent=2))


if __name__ == "__main__":
    main()
