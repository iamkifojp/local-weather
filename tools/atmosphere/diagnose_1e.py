# SPDX-License-Identifier: GPL-3.0-or-later
"""Read-only follow-up to 1E: where the reserved miss sits, and Earth winds that later phases will use."""
from __future__ import annotations

from concurrent.futures import ProcessPoolExecutor
import json
from pathlib import Path

import numpy as np

from . import run_1e as e

p, t, c, r5 = e.p, e.t, e.c, e.r5
OUT = Path(".local/atmosphere/1e-diagnosis")
CASES = {"parity-beta": (e.RESERVED[0], 50), "parity-beta-earth40": (e.RESERVED[2], 50), "11-dev": (Path(p.DEV_WORLDS[0]), 20)}
BASINS = {"NW Pacific": (110, 160, 5, 25, (20, 35)), "NE Pacific": (-130, -95, 8, 22, (20, 35)),
          "N Atlantic": (-75, -25, 8, 25, (20, 35)), "N Indian": (55, 95, 5, 20, (5, 35)),
          "SW Indian": (45, 90, -22, -8, (50, 5)), "Australia / SW Pacific": (110, 180, -22, -8, (50, 5))}


def miss():
    rows = []
    for label, (path, day) in CASES.items():
        world, grid, _ = e.load_world(path)
        states = e.ladder(grid)[0]
        lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
        area = np.cos(np.radians(lat))
        target = p.vec_to_bearing_from(*p.planetsmith_prevailing_wind(lon, lat, world.storm_track_north, world.storm_track_south), .1)
        coast = t.r5b.monsoon_coast(grid, states["P3_belts"][day], p.annual_mean(grid), day)
        away = (grid.land_frac < .1) & ~coast & (np.abs(lat) >= 5) & (np.abs(lat) <= 75)
        s = 1 if day == 20 else -1
        y = s * lat
        for name, (lo, hi) in {"all": (-75, 75), "winter side 5-30": (-30, -5), "winter side 30-60": (-60, -30),
                               "winter side 60-75": (-75, -60), "summer side 5-30": (5, 30),
                               "summer side 30-60": (30, 60), "summer side 60-75": (60, 75)}.items():
            m = away & (y >= lo) & (y < hi)
            if not m.any():
                continue
            row = dict(world=label, day=day, band=name, cells=int(m.sum()), share=float(area[m].sum() / area[away].sum()))
            for arm in (e.ORIGINAL, "P3_belts", "U2_broad", e.FROZEN):
                w = states[arm][day].lower
                q = m & (w.speed >= p.CFG.calm_threshold)
                err = p.angular_diff_deg(w.source_bearing_deg, target)
                row[arm + "_err"] = c.weighted_median(err[q], area[q])
                row[arm + "_over90"] = float(area[q & (err > 90)].sum() / area[q].sum())
                row[arm + "_speed"] = float(np.average(w.speed[m], weights=area[m]))
                row[arm + "_calm"] = float(area[m & ~q].sum() / area[m].sum())
            rows.append(row)
    return rows


def earth(scales):
    world, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, _, _ = p.build_earth_inputs(world, cache, ref)
    st = e.ladder(grid)[0]
    obs = p.reference_fields(ref, grid)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area, sea = np.cos(np.radians(lat)), grid.land_frac <= .5

    def field(source, h):
        if source == "ERA5":
            return np.array([[obs[k][q + e.WIND_CODE[h]] for q in "uv"] for k in e.DAYS])
        return np.array([[getattr(getattr(st[source][k], h), q) * scales[h] for q in "uv"] for k in e.DAYS])

    basins, trades = [], []
    for name, (a, b, lo, hi, days) in BASINS.items():
        m = sea & p.region_mask(lat, lon, (a, b, lo, hi))
        for day in days:
            k = e.DAYS.index(day)
            for h in ("lower", "upper", "mean of both"):
                get = lambda s: (field(s, h) if h != "mean of both" else .5 * (field(s, "lower") + field(s, "upper")))[k]
                truth = get("ERA5")
                for arm in st:
                    w = get(arm)
                    z = r5.score(w[None], truth[None], m, area, [0])
                    uv = lambda f: [float(np.average(f[i][m], weights=area[m])) for i in (0, 1)]
                    basins.append(dict(basin=name, season=e.SEASON[k], height=h, model=arm, within45=z["within45"], opposed=z["opposed"],
                                       mean_u=uv(w)[0], mean_v=uv(w)[1], era5_u=uv(truth)[0], era5_v=uv(truth)[1]))
    for h in e.HEIGHTS:
        for lo, hi in ((-60, -40), (-20, -5), (5, 20), (40, 60)):
            m = sea & (lat >= lo) & (lat < hi)
            for k, season in enumerate(e.SEASON):
                sp = {s: np.hypot(*field(s, h)[k])[m] for s in ("ERA5", e.ORIGINAL, e.FROZEN)}
                trades.append(dict(height=h, band=f"{lo} to {hi}", season=season,
                                   **{f"{s}_mean": float(np.average(v, weights=area[m])) for s, v in sp.items()},
                                   **{f"{s}_p95": float(np.percentile(v, 95)) for s, v in sp.items()}))
    return basins, trades


def largest_step(i):
    """Largest one-day wind change per height, and whether it builds evenly over 20 parts of that day."""
    scales = json.loads((e.OUT / "results.json").read_text())["scales"]
    _, grid, _ = e.load_world(e.RESERVED[i])
    _, anomalies, annual, _ = e.ladder(grid)
    rows = []
    wind = lambda x: {h: np.array([getattr(getattr(st, h), q) for q in "uv"]) for st in [e.any_day(grid, anomalies, annual, x)]
                      for h in e.HEIGHTS}
    year = [wind(float(x)) for x in range(60)]
    for h in e.HEIGHTS:
        steps = [np.hypot(*(year[(x + 1) % 60][h] - year[x][h])) for x in range(60)]
        day = int(np.argmax([x.max() for x in steps]))
        cell = np.unravel_index(steps[day].argmax(), steps[day].shape)
        fine = [wind(day + j / 20)[h] for j in range(21)]
        part = [float(np.hypot(*(b - a))[cell]) for a, b in zip(fine, fine[1:])]
        rows.append(dict(world=e.RESERVED[i].stem, height=h, day=day, largest_ms=float(steps[day].max() * scales[h]),
                         largest_twentieth=max(part) / float(steps[day][cell])))
    return rows


def main():
    scales = json.loads((e.OUT / "results.json").read_text())["scales"]
    OUT.mkdir(parents=True, exist_ok=True)
    rows = miss()
    basins, trades = earth(scales)
    with ProcessPoolExecutor(len(e.RESERVED)) as pool:
        steps = [r for rows_ in pool.map(largest_step, range(len(e.RESERVED))) for r in rows_]
    for name, data in (("daily_steps", steps), ("miss", rows), ("storm_basins", basins), ("ocean_speeds", trades)):
        e._write_csv(OUT / f"{name}.csv", data)
    for r in steps:
        print(r)


if __name__ == "__main__":
    main()
