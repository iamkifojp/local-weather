# SPDX-License-Identifier: GPL-3.0-or-later
"""Read-only follow-up to 1U: FZ against FL, and what the storm-steering error is made of. Selects nothing."""
from __future__ import annotations

from pathlib import Path

import numpy as np

from . import run_1u as r
from .diagnose_1e import BASINS

e, p, S = r.e, r.p, r.SCALES
OUT = Path(".local/atmosphere/1u-diagnosis")
WEIGHTS = (.5, .6, .7, .8, 1.)


def differences():
    rows = []
    for path in (None, *r.DEV):
        grid = r.earth()[5][1] if path is None else e.load_world(path)[1]
        states = r.corrected(grid)[0]
        area = np.cos(np.radians(grid.lat_centers))[:, None] * np.ones_like(grid.land_frac)
        for k, season in zip(e.DAYS, e.SEASON):
            a, b = states["FZ"][k].upper, states["FL"][k].upper
            gap = np.hypot(a.u - b.u, a.v - b.v) * S["upper"]
            moving = (a.speed >= e.CFG.calm_threshold) & (b.speed >= e.CFG.calm_threshold)
            turn = np.degrees(np.abs(np.angle((a.u + 1j * a.v) * np.conj(b.u + 1j * b.v))))
            rows.append(dict(world="Earth" if path is None else path.stem.removeprefix("full-local-weather-"), season=season,
                             mean_ms=float(np.average(gap, weights=area)), max_ms=float(gap.max()), max_turn=float(turn[moving].max())))
    return rows


def steering():
    grid = r.earth()[5][1]
    states = r.corrected(grid)[0]
    obs = p.reference_fields(p.load_reference(), grid)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area, sea = np.cos(np.radians(lat)), grid.land_frac <= .5
    mean = lambda f: np.repeat(f.mean(axis=-1, keepdims=True), f.shape[-1], axis=-1)
    parts, blends = [], []
    for basin, (a, b, lo, hi, days) in BASINS.items():
        m = sea & p.region_mask(lat, lon, (a, b, lo, hi))
        avg = lambda f: float(np.average(f[m], weights=area[m]))
        for k in days:
            season = e.SEASON[e.DAYS.index(k)]
            hi_obs, lo_obs = (np.array([obs[k][q + c] for q in "uv"]) for c in ("250", "850"))
            truth = .5 * (hi_obs + lo_obs)

            def hit(wind, ref):
                z = r.r5.score(wind[None], ref[None], m, area, [0])
                return z["within45"], z["opposed"]

            for n in ("frozen", "FZ", "FL"):
                up_, low = (np.array([getattr(getattr(states[n][k], h), q) for q in "uv"]) * S[h] for h in ("upper", "lower"))
                swap_mean, swap_ew = hit(mean(hi_obs) + up_ - mean(up_), hi_obs), hit(mean(up_) + hi_obs - mean(hi_obs), hi_obs)
                now = hit(up_, hi_obs)
                parts.append(dict(basin=basin, season=season, model=n, within45=now[0], opposed=now[1],
                                  row_mean_u=avg(mean(up_)[0]), era5_row_mean_u=avg(mean(hi_obs)[0]),
                                  east_west_u=avg((up_ - mean(up_))[0]), era5_east_west_u=avg((hi_obs - mean(hi_obs))[0]),
                                  true_row_mean_within45=swap_mean[0], true_east_west_within45=swap_ew[0]))
                for w in WEIGHTS:
                    same, even = hit(w * low + (1 - w) * up_, w * lo_obs + (1 - w) * hi_obs), hit(w * low + (1 - w) * up_, truth)
                    blends.append(dict(basin=basin, season=season, model=n, weight_850=w, same_blend_within45=same[0], same_blend_opposed=same[1],
                                       even_blend_within45=even[0], even_blend_opposed=even[1]))
    return parts, blends


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    parts, blends = steering()
    tables = dict(fz_fl=differences(), error_parts=parts, blends=blends)
    for name, rows in tables.items():
        e._write_csv(OUT / f"{name}.csv", rows)
    r.t.write_json(OUT / "manifest.json", {x.name: p.compute_sha256(x) for x in (Path(__file__), Path(r.up.__file__), *sorted(OUT.glob("*.csv")))})
    for row in tables["fz_fl"] + [x for x in parts if x["model"] == "FZ"] + [x for x in blends if x["model"] == "FZ"]:
        print(*r._fmt(row))


if __name__ == "__main__":
    main()
