# SPDX-License-Identifier: GPL-3.0-or-later
"""Read-only checks behind the 27 December 2026 roadmap revision. Selects and tunes nothing.

1. Does the wind depend on accurate temperature? 2. Does it agree with the wind that placed Planetsmith's rain?
3. How much changes when a world supplies only what any RimWorld planet has?
"""
from __future__ import annotations

from dataclasses import replace
from pathlib import Path

import numpy as np

from . import run_1u as r

e, p, S = r.e, r.p, r.SCALES
OUT = Path(".local/atmosphere/assumptions")
TEMPS = [f"t_sl_{a}{b}" for a in ("", "land_", "water_") for b in ("winter", "summer")]
# RimWorld's seasonal swing in deg C against the share of the way to the pole, for worlds with annual means only.
SWING = ((0, .1, 1), (3, 4, 28))


def final(grid):
    base = e.frozen(grid)
    return {k: r.up.apply(grid, base[k], r.up.OPTIONS["FZ"]) for k in e.DAYS}


def earth():
    data, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(data, cache, ref)
    obs = p.reference_fields(ref, grid)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area, land = np.cos(np.radians(lat)), grid.land_frac > .5
    dec, jun = (inputs["observed_temperature"][k][0] for k in (50, 20))
    seen = {f: np.where((lat > 0) == ("winter" in f), getattr(dec, f), getattr(jun, f)) for f in TEMPS}
    other = e.load_world(r.DEV[1])[1]
    mean = lambda g: (.5 * (g.t_sl_winter + g.t_sl_summer)).mean(axis=1, keepdims=True)
    arms = {"Earth test input": grid, "observed sea temperature": replace(grid, **{f: seen[f] for f in TEMPS if "water" in f}),
            "observed temperature": replace(grid, **seen),
            "Planetsmith latitude profile": replace(grid, **{f: getattr(grid, f) - mean(grid) + mean(other) for f in TEMPS})}
    rows = []
    for name, g in arms.items():
        states = final(g)
        for h in e.HEIGHTS:
            truth = np.array([[obs[k][q + e.WIND_CODE[h]] for q in "uv"] for k in e.DAYS])
            wind = np.array([[getattr(getattr(states[k], h), q) * S[h] for q in "uv"] for k in e.DAYS])
            speed = [float((np.hypot(w[:, 0], w[:, 1]) * area).sum()) for w in (wind, truth)]
            for region, m in (("world", land | ~land), ("land", land)):
                z = r.r5.score(wind, truth, m, area, range(4))
                rows.append(dict(input=name, height=h, region=region, within45=z["within45"], opposed=z["opposed"], speed_ratio=speed[0] / speed[1]))
    return rows


def turned(a, b, mask, area):
    """Share of moving air turned more than 45 and 90 degrees, averaged over the four dates, and median speed ratio."""
    out = []
    for k in e.DAYS:
        for_h = []
        for h in e.HEIGHTS:
            x, y = getattr(a[k], h), getattr(b[k], h)
            ok = mask & (x.speed >= e.CFG.calm_threshold) & (y.speed >= e.CFG.calm_threshold)
            t = np.degrees(np.abs(np.angle((x.u + 1j * x.v) * np.conj(y.u + 1j * y.v))))[ok]
            for_h.append([np.average(t > 45, weights=area[ok]), np.average(t > 90, weights=area[ok]), np.median((y.speed / x.speed)[ok])])
        out.append(for_h)
    return np.mean(out, axis=0)


def worlds():
    rain, fewer = [], []
    for path in r.DEV:
        label = path.stem.removeprefix("full-local-weather-")
        world, grid, _ = e.load_world(path)
        lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
        area, land = np.cos(np.radians(lat)), grid.land_frac > .5
        full = final(grid)
        belt = p.planetsmith_prevailing_wind(lon, lat, world.storm_track_north, world.storm_track_south)
        annual = sum(full[k].surface.u + 1j * full[k].surface.v for k in e.DAYS) / 4
        t = np.degrees(np.abs(np.angle(annual * np.conj(belt[0] + 1j * belt[1]))))[land]
        rain.append(dict(world=label, land_within45=float(np.average(t <= 45, weights=area[land])),
                         land_opposed=float(np.average(t > 90, weights=area[land]))))
        swing = np.interp(np.abs(world.lat_deg) / 90, *SWING)
        annual_t = .5 * (world.winter_temp_c + world.summer_temp_c)
        straight = dict(storm_track_north=None, storm_track_south=None, belt_lat_deg=None)
        for name, w in (("no storm track", replace(world, **straight)),
                        ("no seasonal temperatures", replace(world, winter_temp_c=annual_t - swing, summer_temp_c=annual_t + swing)),
                        ("all optional fields", replace(world, winter_temp_c=annual_t - swing, summer_temp_c=annual_t + swing,
                                                       continentality=None, aridity_moisture=None, **straight))):
            g = p.prepare_grid(w, e.CFG)
            other = final(g)
            for region, m in (("world", land | ~land), ("land", land)):
                for h, x in zip(e.HEIGHTS, turned(full, other, m, area)):
                    fewer.append(dict(world=label, missing=name, region=region, height=h, turned45=float(x[0]), turned90=float(x[1]), speed_ratio=float(x[2])))
    return rain, fewer


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rain, fewer = worlds()
    for name, rows in (("temperature", earth()), ("rain_wind", rain), ("fewer_inputs", fewer)):
        e._write_csv(OUT / f"{name}.csv", rows)
        for row in rows:
            print(name, *r._fmt(row))
    r.t.write_json(OUT / "manifest.json", {x.name: p.compute_sha256(x) for x in (Path(__file__), *sorted(OUT.glob("*.csv")))})


if __name__ == "__main__":
    main()
