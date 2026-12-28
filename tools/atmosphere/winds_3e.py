# SPDX-License-Identifier: GPL-3.0-or-later
"""How much do real temperatures change the unchanged wind model on Earth?"""
from concurrent.futures import ProcessPoolExecutor
import csv
import pickle

import numpy as np

from . import calibrate_3e as c, climate_3e as cl, run_3a as a, structure_3b as s
from .bench_3e import OUT
from .run_1c import interpolate, season_mean

MONTHS = ((2, 3, 4), (5, 6, 7), (8, 9, 10), (11, 0, 1))
NAMES = ("spring", "summer", "autumn", "winter")
BANDS = {"tropics 5-20": (5, 20), "subtropics 20-35": (20, 35), "mid 35-60": (35, 60)}


def fields(arm):
    g = cl.grid(arm)
    flow = np.concatenate(a.fields(g), axis=1)
    bg, seas = s.ocean.trace.prepare(g, a.e.CFG and -1401110502)
    states = bg._states
    surface = np.array([[x.surface.u, x.surface.v] for x in states])*a.r.SCALES["surface"]
    out = dict(lat=g.lat_centers, lon=g.lon_centers, land=g.land_frac, ocean=g.ocean_frac, flow=flow, sea=seas, surface=surface)
    with (OUT/f"winds-{arm}.pkl").open("wb") as f:
        pickle.dump(out, f)
    return out


def main():
    with ProcessPoolExecutor(3) as pool:
        got = dict(zip(cl.ARMS, pool.map(fields, cl.ARMS)))
    ref = np.load(".local/atmosphere/1c/era5_monthly.npz")
    sst = np.load(".local/atmosphere/1d/sst.npz")["sst"]
    days, rows = ref["month_days"], []
    o = got["mod"]
    lon, lat = np.meshgrid(o["lon"], o["lat"])
    at = lambda f, m: interpolate(season_mean(f, days, m), ref["lat"], ref["lon"], lat, lon)
    for i, months in enumerate(MONTHS):
        era = {k: at(ref[k], months) for k in ("u850", "v850", "u250", "v250", "u10", "v10")}
        era["sst"] = at(sst, months)
        for arm, x in got.items():
            u8, v8, u2, v2 = x["flow"][i] if x["flow"].shape[0] == 4 else x["flow"][:, i]
            for band, (lo, hi) in BANDS.items():
                m = (abs(lat) >= lo) & (abs(lat) < hi) & (x["ocean"] > .5) & (x["land"] < .3) & np.isfinite(era["sst"])
                w = np.cos(np.radians(lat[m]))
                mean = lambda z: float(np.average(z[m], weights=w))
                rows.append(dict(arm=arm, season=NAMES[i], band=band,
                    sea=mean(x["sea"][i]), sea_real=mean(era["sst"]), sea_error=mean(abs(x["sea"][i]-era["sst"])),
                    shear=mean(np.hypot(u2-u8, v2-v8)), shear_real=mean(np.hypot(era["u250"]-era["u850"], era["v250"]-era["v850"])),
                    upper_east=mean(u2), upper_east_real=mean(era["u250"]), lower_east=mean(u8), lower_east_real=mean(era["u850"]),
                    upper_error=mean(np.hypot(u2-era["u250"], v2-era["v250"])), lower_error=mean(np.hypot(u8-era["u850"], v8-era["v850"])),
                    surface_error=mean(np.hypot(x["surface"][i, 0]-era["u10"], x["surface"][i, 1]-era["v10"]))))
    c.DOC.mkdir(parents=True, exist_ok=True)
    with (c.DOC/"winds.csv").open("w") as f:
        z = csv.DictWriter(f, rows[0], lineterminator="\n")
        z.writeheader()
        z.writerows({k: v if isinstance(v, str) else round(v, 3) for k, v in r.items()} for r in rows)
    keys = [k for k in rows[0] if k not in ("arm", "season", "band")]
    print("annual means\n"+" ".join(["arm/band".ljust(22)]+[k[:11].rjust(11) for k in keys]))
    for band in BANDS:
        for arm in cl.ARMS:
            g = [r for r in rows if r["arm"] == arm and r["band"] == band]
            print(f"{arm} {band}".ljust(22), *(f"{np.mean([r[k] for r in g]):11.1f}" for k in keys))


if __name__ == "__main__":
    main()
