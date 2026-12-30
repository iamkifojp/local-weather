# SPDX-License-Identifier: GPL-3.0-or-later
"""How much each wind layer changes, and whether the surface follows the air above. ERA5 2018 against the model.

python -m tools.atmosphere.layers_6c2 points   writes the sample points for layers_6c2/Program.cs
python -m tools.atmosphere.layers_6c2          compares
python -m tools.atmosphere.layers_6c2 ratios   tests the layer ratios and simple multiplication
"""
import csv
import json
import sys
from pathlib import Path
import numpy as np

ROOT = Path(".local/atmosphere/6c2/layers")
SRC = ROOT / "era5"
LEVELS = ("surface", 850, 250)
FIRST = np.datetime64("1959-01-01T00") + np.timedelta64(862 * 100 * 6, "h")
STEPS = 1460


def cities():
    with open(".local/atmosphere/6c1/cities_summary.csv") as f:
        return [(r["city"], float(r["tile_lon"]), float(r["tile_lat"])) for r in csv.DictReader(f) if r["split"] == "calibration"]


def points():
    """Calibration cities, then 600 evenly spread points within 75 degrees of the equator."""
    k = np.arange(600) + .5
    lat = np.degrees(np.arcsin((1 - 2 * k / 600) * np.sin(np.radians(75))))
    lon = (k * 137.50776405) % 360 - 180
    return np.array([(a, b) for _, a, b in cities()] + list(zip(lon, lat)))


def era():
    """Complex east + i north, indexed [level, time, lat, lon]."""
    from numcodecs import Blosc
    meta = json.loads((SRC / "zmetadata.json").read_text())["metadata"]

    def read(name, var, chunk):
        spec = meta[f"{var}/.zarray"]
        return np.frombuffer(Blosc().decode((SRC / f"{name}__{chunk}").read_bytes()), spec["dtype"]).reshape(spec["chunks"])
    lat, lon, level = (read(n, n, 0) for n in ("latitude", "longitude", "level"))
    parts = []
    for c in range(862, 877):
        w = {}
        for v in "uv":
            up = read(v, f"{v}_component_of_wind", c)
            w[v] = np.stack([read(v + "10", f"10m_{v}_component_of_wind", c)] + [up[:, list(level).index(p)] for p in LEVELS[1:]])
        parts.append(w["u"] + 1j * w["v"])
    a = np.concatenate(parts, axis=1)[:, :STEPS].transpose(0, 1, 3, 2).astype(complex)
    assert np.isfinite(a).all() and lat[0] < lat[-1]
    return a, lat, lon


def at(field, lat, lon, x, y):
    """Bilinear, periodic in longitude. Returns [..., point]."""
    fx = ((np.asarray(x) - lon[0]) % 360) / (lon[1] - lon[0])
    fy = np.clip((np.asarray(y) - lat[0]) / (lat[1] - lat[0]), 0, len(lat) - 1.0001)
    j, i = fx.astype(int), fy.astype(int)
    a, b, n = fx - j, fy - i, len(lon)
    return ((field[..., i, j % n] * (1 - a) + field[..., i, (j + 1) % n] * a) * (1 - b)
            + (field[..., i + 1, j % n] * (1 - a) + field[..., i + 1, (j + 1) % n] * a) * b)


def seasonal(z, year):
    """Annual and half-yearly harmonics along time (axis 1), fitted by least squares."""
    t = 2 * np.pi * np.arange(z.shape[1]) / year
    basis = np.stack([np.ones_like(t)] + [f(k * t) for k in (1, 2) for f in (np.cos, np.sin)], 1)
    shape = z.shape
    flat = z.transpose(1, 0, 2).reshape(shape[1], -1)
    fit = basis @ np.linalg.lstsq(basis.astype(complex), flat, rcond=None)[0]
    return fit.reshape(shape[1], shape[0], shape[2]).transpose(1, 0, 2)


def describe(z, dev):
    """Per level and point: mean speed, RMS departure, mean and median 24 h speed change, RMS 24 h vector change."""
    s = abs(z)
    step = abs(s[:, 4:] - s[:, :-4])
    return dict(speed=s.mean(1), departure=np.sqrt((abs(dev) ** 2).mean(1)), change=step.mean(1), median=np.median(step, 1),
                vector=np.sqrt((abs(z[:, 4:] - z[:, :-4]) ** 2).mean(1)), quiet=100 * (abs(dev) < .5).mean(1))


def explained(target, predictors, folds=5, block=40, ridge=1.):
    """Share of a complex series explained out of sample by others. Ten-day blocks, with two-day gaps around each test."""
    y = np.c_[target.real, target.imag]
    x = np.concatenate([np.c_[p.real, p.imag] for p in predictors], 1)
    x = (x - x.mean(0)) / x.std(0)
    n, group = len(y), np.arange(len(y)) // block % folds
    left = total = 0.
    for g in range(folds):
        test = group == g
        near = np.convolve(test, np.ones(17), "same") > 0
        a, b = x[~near], y[~near]
        m = b.mean(0)
        beta = np.linalg.solve(a.T @ a + ridge * n / 100 * np.eye(x.shape[1]), a.T @ (b - m))
        left += ((y[test] - m - x[test] @ beta) ** 2).sum()
        total += ((y[test] - m) ** 2).sum()
    return 1 - left / total


def compare():
    field, lat, lon = era()
    pts, names = points(), [c[0] for c in cities()]
    k = len(names)
    e = at(field, lat, lon, pts[:, 0], pts[:, 1])
    # Dates: correlate with the independent hourly city records.
    records = json.loads(Path(".local/atmosphere/6c1/cities_era5.json").read_text())
    print("Date check, correlation of six-hourly eastward wind with the city record, shifts -24 to +24 h")
    for n, name in enumerate(names):
        h = records[name]["hourly"]
        start = int((FIRST - np.datetime64(h["time"][0])) / np.timedelta64(1, "h"))
        u = -np.sin(np.radians(np.array(h["wind_direction_10m"], float))) * np.array(h["wind_speed_10m"], float)
        row = [np.corrcoef(u[start + d:start + d + STEPS * 6:6], e[0, :, n].real)[0, 1] for d in (-24, -12, -6, 0, 6, 12, 24)]
        print(" ", name, np.round(row, 2))
    raw = np.fromfile(ROOT / "model.bin").reshape(len(pts), 2, -1, 3, 2)
    raw = (raw[..., 0] + 1j * raw[..., 1]).transpose(1, 3, 2, 0)
    m = raw[0]
    de, dm = e - seasonal(e, STEPS), m - seasonal(m, 240)
    stats = {"ERA5": describe(e, de), "model": describe(m, dm)}
    y = abs(pts[:, 1])
    glob = np.arange(len(pts)) >= k
    groups = {"11 cities": ~glob, "globe": glob, "0-20": glob & (y < 20), "20-35": glob & (y >= 20) & (y < 35),
              "35-60": glob & (y >= 35) & (y < 60), "60-75": glob & (y >= 60)}
    for key in ("speed", "departure", "change", "median", "vector", "quiet"):
        print(f"\n{key}: ERA5 surface/850/250 | model surface/850/250")
        for g, mask in groups.items():
            print(f"  {g:10}", *(np.round(stats[s][key][:, mask].mean(1), 2) for s in stats))
    print("\nShare of surface departures explained out of sample")
    jet = [at(field, lat, lon, pts[:, 0] + a, np.clip(pts[:, 1] + b, -84, 84)) for a in (-15, 0, 15) for b in (-6, 0, 6)]
    jet = [(j - seasonal(j, STEPS))[2] for j in jet]
    rng = np.random.default_rng(6)
    rows = []
    for n in range(len(pts)):
        s = de[0, :, n]
        mod = dm[:, :, n]
        rows.append([explained(s, [de[1, :, n]]), explained(s, [de[2, :, n]]), explained(s, [j[:, n] for j in jet]),
                     explained(s, [np.roll(j[:, n], int(rng.integers(300, 1100))) for j in jet]),
                     explained(mod[0], [mod[2]]) if mod[0].std() > .05 else np.nan])
    rows = np.array(rows)
    print("  group: 850 above | 250 above | 250 within 15 x 6 deg | same, dates shuffled | model 250 above")
    for g, mask in groups.items():
        print(f"  {g:10}", np.round(np.nanmean(rows[mask], 0), 2))
    print("\nDo windy fortnights aloft bring changeable fortnights below? Correlation across 10-day blocks, seasons removed")

    def blocks(a):
        return a[:len(a) // 40 * 40].reshape(-1, 40, *a.shape[1:])
    act = np.sqrt((abs(blocks(de[0])) ** 2).mean(1))
    aloft = blocks(abs(e[2])).mean(1)
    t = 2 * np.pi * np.arange(len(act)) * 40 / STEPS
    b = np.stack([np.ones_like(t), np.cos(t), np.sin(t), np.cos(2 * t), np.sin(2 * t)], 1)
    act, aloft = (a - b @ np.linalg.lstsq(b, a, rcond=None)[0] for a in (act, aloft))
    corr = (act * aloft).mean(0) / act.std(0) / aloft.std(0)
    for g, mask in groups.items():
        print(f"  {g:10} mean {corr[mask].mean():.2f}, positive {100 * (corr[mask] > 0).mean():.0f}%")
    print("\nSurface departures: autocorrelation at 6, 12, 24, 48 h, and with a point 6, 11, 17, 28 deg east (longitude) away")
    for label, d in (("ERA5", de[0]), ("model", dm[0])):
        for g, mask in groups.items():
            p = (abs(d[:, mask]) ** 2).mean(0)
            print(f"  {label:6}{g:10}", *(round(float(np.nanmean((d[q:, mask] * d[:-q, mask].conj()).real.mean(0) / p)), 2) for q in (1, 2, 4, 8)))
    base = field[0] - seasonal(field[0].reshape(1, STEPS, -1), STEPS).reshape(field[0].shape)
    for lo, hi in ((0, 20), (20, 35), (35, 60), (60, 75)):
        band = (abs(lat) >= lo) & (abs(lat) < hi)
        d = base[:, band]
        print(f"  ERA5 {lo}-{hi}", *(round(float((d * np.roll(d, -q, 2).conj()).real.mean() / (abs(d) ** 2).mean()), 2) for q in (1, 2, 3, 5)))
    print("\nCity: ERA5 24 h speed change surface/850/250 | model | surface explained by 850, 250 above, 250 nearby")
    for n, name in enumerate(names):
        print(" ", name, *(np.round(stats[s]["change"][:, n], 2) for s in stats), np.round(rows[n, :3], 2))


def ratios():
    field, lat, lon = era()
    pts = points()
    k = len(cities())
    e = at(field, lat, lon, pts[:, 0], pts[:, 1])
    de = e - seasonal(e, STEPS)
    raw = np.fromfile(ROOT / "model.bin").reshape(len(pts), 2, -1, 3, 2)
    model, steady = (raw[..., 0] + 1j * raw[..., 1]).transpose(1, 3, 2, 0)
    moving = model - steady
    mask = np.arange(len(pts)) < k
    gap = describe(e, de)["change"][:, mask].mean(1) / describe(model, moving)["change"][:, mask].mean(1)
    print("Cities, surface/850/250. ERA5 change over model change", gap.round(2))
    for label, z in (("ERA5", e), ("model", model), ("multiplied", steady + gap[:, None, None] * moving)):
        s = abs(z[:, :, mask])
        step = abs(s[:, 4:] - s[:, :-4])
        print(f"  {label:10} 24 h mean", step.mean((1, 2)).round(2), "median", np.median(step, 1).mean(1).round(2),
              "P99", np.percentile(s, 99, axis=1).mean(1).round(1), "max", s.max((1, 2)).round(1))
    y = abs(pts[:, 1])
    slopes = np.array([1, .75, .35])
    print("RMS departures relative to the surface, ERA5 | passing systems | pressure slopes that would match")
    for label, m in (("cities", mask), ("globe", ~mask), *((f"{a}-{b}", ~mask & (y >= a) & (y < b)) for a, b in ((0, 20), (20, 35), (35, 60), (60, 75)))):
        a, b = (np.sqrt((abs(d) ** 2).mean(1))[:, m].mean(1) for d in (de, moving))
        print(f"  {label:7}", (a / a[0]).round(2), (b / b[0]).round(2), (slopes * (a / a[0]) / (b / b[0])).round(2))


if __name__ == "__main__":
    if sys.argv[1:] == ["points"]:
        np.savetxt(ROOT / "points.txt", points(), fmt="%.5f")
    elif sys.argv[1:] == ["ratios"]:
        ratios()
    else:
        compare()
