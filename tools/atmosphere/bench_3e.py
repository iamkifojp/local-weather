# SPDX-License-Identifier: GPL-3.0-or-later
"""Observed typhoons with the conditions our Earth model gives them and the ERA5 climate they had."""
from concurrent.futures import ProcessPoolExecutor
from datetime import datetime
from pathlib import Path

import numpy as np

from . import lifecycle_3c2 as f, run_3c as old, tracks_3a2 as t
from .run_3c2 import earth_clock

OUT = Path(".local/atmosphere/3e")
STEPS = 57  # Every six hours through hour 336.
FIELDS = ("lon", "lat", "wind", "land", "sst", "q", "shear", "real_sst", "real_q", "real_shear", "u_lo", "v_lo", "u_hi", "v_hi")


class Climate:
    """ERA5 monthly climate, linear between mid-months and bilinear in space."""
    def __init__(self):
        w = np.load(".local/atmosphere/1c/era5_monthly.npz")
        self.lat, self.lon = w["lat"], w["lon"]
        s = np.load(".local/atmosphere/1d/sst.npz")
        assert np.array_equal(s["lat"], self.lat) and np.array_equal(s["lon"], self.lon)
        self.f = np.stack([w["u850"], w["v850"], w["u250"], w["v250"], s["sst"]])

    def at(self, lon, lat, date):
        first = datetime(date.year, 1, 1)
        return self.year(lon, lat, (date-first)/(datetime(date.year+1, 1, 1)-first))

    def year(self, lon, lat, frac):
        m = frac*12-.5
        m0, fm = int(np.floor(m)), m-np.floor(m)
        order = 1 if self.lat[1] > self.lat[0] else -1
        i = np.interp(lat, self.lat[::order], np.arange(len(self.lat)))
        i = i if order == 1 else len(self.lat)-1-i
        j = ((lon-self.lon[0]) % 360)/(360/len(self.lon))
        i0, j0 = min(int(i), len(self.lat)-2), int(j)
        val, wt = np.zeros(5), np.zeros(5)
        for a, wa in ((m0, 1-fm), (m0+1, fm)):
            for b, wb in ((i0, 1-i+i0), (i0+1, i-i0)):
                for c, wc in ((j0, 1-j+j0), (j0+1, j-j0)):
                    x = self.f[:, a % 12, b, c % len(self.lon)]
                    ok = np.isfinite(x)
                    val[ok] += wa*wb*wc*x[ok]
                    wt[ok] += wa*wb*wc
        out = np.where(wt > .2, val/np.maximum(wt, 1e-9), np.nan)
        if out[4] > 100:
            out[4] -= 273.15
        return out


def part(n, of=3):
    env, obs, real = old.earth_environment(), old.observed(), Climate()
    out = {}
    for sid in list(obs)[n::of]:
        rows, clock = obs[sid], earth_clock(datetime.fromisoformat(obs[sid][0]["date"]))
        last = max((i for i, r in enumerate(rows) if r["kt"] and float(r["kt"]) >= 20), default=None)
        if last is None:
            continue
        x = np.full((STEPS, len(FIELDS)), np.nan)
        for r in rows[:last+1]:
            h = (r["tick"]-rows[0]["tick"])/t.HOUR
            if h % 6 or h > 336:
                continue
            season, weather, _ = clock.at(int(h))
            e = f.environment(env, r["lon"], r["lat"], season, weather)
            c = real.at(r["lon"], r["lat"], datetime.fromisoformat(r["date"]))
            factor = lambda s: np.clip((s-12)/14, .25, 1)
            base = e.sst_c if np.isfinite(e.sst_c) else e.t_sl_c
            q = float(np.clip(e.q_env*factor(c[4])/factor(base), .05, 1)) if np.isfinite(c[4]) else e.q_env
            x[int(h)//6] = (r["lon"], r["lat"], float(r["kt"])*.514444 if r["kt"] else np.nan, e.land, e.sst_c, e.q_env,
                            e.shear_ms, c[4], q, np.hypot(c[2]-c[0], c[3]-c[1]), *c[:4])
        out[sid] = x, rows[0]["year"], rows[last]["tick"]-rows[0]["tick"]
    return out


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(3) as pool:
        data = {k: v for d in pool.map(part, range(3)) for k, v in d.items()}
    ids = sorted(data)
    np.savez_compressed(OUT/"bench.npz", ids=np.array(ids), x=np.stack([data[k][0] for k in ids]), fields=np.array(FIELDS),
                        year=np.array([data[k][1] for k in ids]), hours=np.array([data[k][2]/t.HOUR for k in ids]))
    print(len(ids), "storms")


if __name__ == "__main__":
    main()
