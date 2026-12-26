# SPDX-License-Identifier: GPL-3.0-or-later
"""Read-only review of 1U-2: did its heat source exist on Earth, and does the idea work with observed temperature?

Observed temperature is a diagnostic only. It can never be a candidate, because generated worlds have none.
"""
from __future__ import annotations

from dataclasses import replace
from pathlib import Path

import numpy as np

from . import run_1u as r, steering_1u2 as trial
from .diagnose_1e import BASINS

e, p, S = r.e, r.p, r.SCALES
OUT = Path(".local/atmosphere/1u2-review")


def main():
    data, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid = p.build_earth_inputs(data, cache, ref)[0]
    obs, base = p.reference_fields(ref, grid), e.frozen(grid)
    fz = {k: r.up.apply(grid, base[k], r.up.OPTIONS["FZ"]) for k in e.DAYS}
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area, sea = np.cos(np.radians(lat)), grid.land_frac <= .5
    box = lambda a, b, lo, hi: sea & p.region_mask(lat, lon, (a, b, lo, hi))
    model, seen = {k: base[k].t_sl_c for k in e.DAYS}, {k: obs[k]["t2m"] for k in e.DAYS}
    heat, scores = [], []
    for source, temp in (("model", model), ("ERA5", seen)):
        for k, season in zip(e.DAYS, e.SEASON):
            t = temp[k]
            q = sea & (np.abs(lat) <= 20)
            warm = (t > t.mean(axis=1, keepdims=True))[q]
            west, east = t[box(130, 170, -5, 5)].mean(), t[box(-140, -90, -5, 5)].mean()
            heat.append(dict(source=source, season=season, west_pacific_c=float(west), east_pacific_c=float(east),
                             contrast_c=float(west - east), tropical_sea_warmer_than_row=float(np.average(warm, weights=area[q]))))
    truth = {h: np.array([[obs[k][q + e.WIND_CODE[h]] for q in "uv"] for k in e.DAYS]) for h in ("upper", "lower")}
    wind = lambda s, h: np.array([[getattr(getattr(s[k], h), q) * S[h] for q in "uv"] for k in e.DAYS])
    masks = {"World": np.ones_like(sea), **{n: e.six._ranking_masks(lat, lon, sea, ~sea)[n] for n in ("Equatorial Pacific", "Equatorial Atlantic")}}
    arms = {"FZ": fz, **{f"{o}, {n}": {k: trial.apply(grid, replace(fz[k], t_sl_c=t[k]), o) for k in e.DAYS}
                         for o in trial.OPTIONS[1:] for n, t in (("model", model), ("ERA5", seen))}}
    for name, s in arms.items():
        upper, lower = wind(s, "upper"), wind(s, "lower")
        for region, m in masks.items():
            z = r.r5.score(upper, truth["upper"], m, area, range(4))
            scores.append(dict(arm=name, layer="upper", region=region, season="all", within45=z["within45"], opposed=z["opposed"]))
        for region, (a, b, lo, hi, days) in BASINS.items():
            for d in days:
                i = e.DAYS.index(d)
                z = r.r5.score((upper + lower) / 2, (truth["upper"] + truth["lower"]) / 2, box(a, b, lo, hi), area, [i])
                scores.append(dict(arm=name, layer="blend", region=region, season=e.SEASON[i], within45=z["within45"], opposed=z["opposed"]))
    OUT.mkdir(parents=True, exist_ok=True)
    for name, rows in (("heat", heat), ("scores", scores)):
        e._write_csv(OUT / f"{name}.csv", rows)
        for row in rows:
            print(*r._fmt(row))
    r.t.write_json(OUT / "manifest.json", {x.name: p.compute_sha256(x) for x in (Path(__file__), Path(trial.__file__), *sorted(OUT.glob("*.csv")))})


if __name__ == "__main__":
    main()
