# SPDX-License-Identifier: GPL-3.0-or-later
"""3A-2 band review. Reads saved pairs and tracks. Diagnostic only, both year splits already seen."""
from collections import defaultdict
import csv
import gzip
from itertools import combinations, groupby

import numpy as np

from . import run_3a as a
from .band_3a2 import OUT, TyphoonBand
from .tracks_3a2 import DAY, HOUR, YEAR

KEYS = ("split", "season", "lat_bin", "intensity")


def score(rows, lo, hi, grid):
    """Count-weighted group vector error for even / odd years, with the band rule and 2 m/s drift."""
    lat, lon = np.array([[float(r[k]) for r in rows] for k in ("lat", "lon")])
    season = np.array([a.e.SEASON.index(r["season"]) for r in rows])
    wind = np.empty((2, 2, len(rows)))
    for i in range(4):
        pick = season == i
        for j, field in enumerate((lo, hi)):
            for c in range(2):
                wind[j, c, pick] = a.interpolate(field[i, c], grid.lat_centers, grid.lon_centers, lat[pick], lon[pick])
    north = np.array([TyphoonBand.weights(y)["w_north"] for y in lat])
    pred = np.array(TyphoonBand.blend(*wind, .25, north)) + 2*a.drift(lat)
    obs = np.array([[float(r[c]) for r in rows] for c in "uv"])
    groups = defaultdict(list)
    for i, r in enumerate(rows):
        groups[tuple(r[k] for k in KEYS)].append(i)
    result = []
    for split in ("even", "odd"):
        ids = [g for k, g in groups.items() if k[0] == split and len(g) >= 10 and len({rows[i]["sid"] for i in g}) >= 3]
        errors = [np.hypot(*(pred[:, g].mean(axis=1)-obs[:, g].mean(axis=1))) for g in ids]
        result.append(np.average(errors, weights=[len(g) for g in ids]))
    return "{:.2f} / {:.2f}".format(*result)


def pacific():
    data, cache, _ = a.p.load_verified_1b_cache()
    ref = a.p.load_reference()
    grid = a.p.build_earth_inputs(data, cache, ref)[0]
    model, era = a.fields(grid), a.reference(grid, ref)[:2]
    mean, truth = (f.mean(axis=-1, keepdims=True) for f in (model, era))
    winds = {"Model": model, "ERA5 latitude means": truth+model-mean,
             "ERA5 east-west pattern": mean+era-truth, "ERA5 both": era}
    with (a.OUT/"pairs.csv").open() as f:
        rows = list(csv.DictReader(f))
    south = [r for r in rows if r["basin"] == "Australia / SW Pacific"]
    samples = {"155-180E": [r for r in south if float(r["lon"]) >= 155],
               "110-<155E": [r for r in south if float(r["lon"]) < 155],
               "NW typhoons": [r for r in rows if r["basin"] == "NW Pacific" and float(r["kt"]) >= 64]}
    for name, field in winds.items():
        print(f"{name:24}", *[f"{k} {score(v, *field, grid)}" for k, v in samples.items()], sep="   ")


def position(track, hours):
    """Interpolated centre at an age in hours, or None after the end."""
    x, y, tick = np.array(track).T
    age = (tick-tick[0])/HOUR
    if hours > age[-1]:
        return None
    x, y = np.radians([x, y])
    point = [np.interp(hours, age, p) for p in (np.cos(y)*np.cos(x), np.cos(y)*np.sin(x), np.sin(y))]
    return np.degrees([np.arctan2(point[1], point[0]), np.arcsin(point[2]/np.linalg.norm(point))])


def gap(p, q):
    return np.degrees(a.displacement(*p, *q)[0])


def repeats():
    control, band, source = defaultdict(list), defaultdict(list), {}
    with (a.OUT/"calendar.csv").open() as f:
        for r in csv.DictReader(f):
            key = r["world"], r["id"]
            source[key] = r["source"], int(r["start"])
            control[key].append((float(r["lon"]), float(r["lat"]), int(r["tick"])))
    with gzip.open(OUT/"tracks.csv.gz", "rt") as f:
        for r in csv.DictReader(f):
            if r["speed"] == "physical" and r["active"] == "True":
                band[r["world"], r["id"]].append((float(r["lon"]), float(r["lat"]), int(r["tick"])))
    births = [k for k in control if source[k][1] >= 0]
    bins, apart = defaultdict(list), []
    for k, j in combinations(births, 2):
        if k[0] != j[0] or source[k][0] != source[j][0]:
            continue
        days = abs(source[k][1]-source[j][1])/DAY
        apart.append(days)
        season = min(days % (YEAR/DAY), -days % (YEAR/DAY))
        ends = [position(t[s], 120) for t in (control, band) for s in (k, j)]
        if all(p is not None for p in ends):
            label = next(n for n, top in (("0-2", 2), ("2-5", 5), ("5-10", 10), (">10", 31)) if season <= top)
            bins[label].append((gap(*ends[:2]), gap(*ends[2:])))
    for label in ("0-2", "2-5", "5-10", ">10"):
        print("Date gap", label, "pairs", len(bins[label]), "median day-5 separation 1.1 / band",
              *np.median(bins[label], axis=0).round(2))
    print("Same birthplace, actual days apart: minimum", round(min(apart), 1), "within 5",
          sum(d <= 5 for d in apart), "within 10", sum(d <= 10 for d in apart), "of", len(apart))


if __name__ == "__main__":
    pacific()
    repeats()
