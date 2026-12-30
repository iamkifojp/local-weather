# SPDX-License-Identifier: GPL-3.0-or-later
"""Fixed-track outer wind sensitivities and a separate northern Australian comparison."""
import csv

import numpy as np

from ...run_1c import interpolate, season_mean
from .exposure import OUT, ROOT, SOURCE, p95, read

DEST = OUT / "taper"
GALE = 34 * .514444
METRICS = ("p95_ms", "mean_ms", "at_least_5_pct", "below_3_pct")


def save(name, rows, dest=DEST):
    with (dest / name).open("w") as f:
        writer = csv.DictWriter(f, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        for row in rows:
            writer.writerow({k: round(float(v), 4) if isinstance(v, (float, np.floating)) else v
                             for k, v in row.items()})


def smooth(x):
    s = np.clip(x, 0, 1)
    return s*s*(3-2*s)


def trial(tile, dest=DEST, validate=False):
    storm, cloud, baseline = np.loadtxt(dest / f"{tile}.csv", delimiter=",", skiprows=1,
                                        usecols=(6, 5, 7), unpack=True)
    passes = list(read(dest / f"{tile}-passes.csv"))
    h = np.array([int(r["hour"]) for r in passes], dtype=int)
    km, wind, peak = [np.array([float(r[k]) for r in passes]) for k in ("km", "wind", "peak_km")]
    maximum = np.zeros_like(storm)
    np.maximum.at(maximum, h, wind)
    np.testing.assert_array_equal(maximum, storm)
    np.testing.assert_allclose(np.maximum(cloud, storm), baseline, atol=.0001)
    yield "baseline", baseline, storm
    bands = ((250, 1000),) if validate else ((500, 1500), (250, 1000))
    for start, end in bands:
        # Begin outside the strongest ring even for an unusually broad weak storm.
        fade = smooth((km-np.maximum(start, peak))/(end-start)) * smooth((GALE-wind)/(GALE-12))
        for fraction in ((1.,) if validate else (.5, 1.)):
            changed = wind*(1-fraction*fade)
            protected = (km <= peak) | (wind >= GALE) | (km <= start)
            np.testing.assert_array_equal(changed[protected], wind[protected])
            if np.any((changed > wind) | (changed < 0)):
                raise ValueError(tile)
            retained = np.zeros_like(storm)
            np.maximum.at(retained, h, changed)
            np.testing.assert_array_equal(storm >= GALE, retained >= GALE)
            # Preserve original single-precision local output when the winner is unchanged.
            local = np.where(retained < storm, np.maximum(cloud, retained).astype(np.float32), baseline)
            if np.any(local > baseline + .0001):
                raise ValueError(tile)
            np.testing.assert_array_equal(local >= GALE, baseline >= GALE)
            yield f"{start}-{end}-{fraction:.0%}", local, retained


def sites():
    refs = {r["tile"]: r for r in read(SOURCE / "cities_summary.csv")}
    coast = {r["city"] for r in read(OUT / "ocean/terrain.csv") if float(r["ocean"]) >= .05}
    results, summary = [], []
    for tile, ref in refs.items():
        for arm, local, storms in trial(tile):
            results.append(dict(city=ref["city"], split=ref["split"], coastal=int(ref["city"] in coast),
                                arm=arm, ref_p95=float(ref["p95_ms"]), p95_ms=p95(local), mean_ms=local.mean(),
                                at_least_5_pct=100*np.mean(local>=5), below_3_pct=100*np.mean(local<3),
                                storm_h5=sum(storms>=5), storm_h12=sum(storms>=12),
                                storm_gale=sum(storms>=17.5), peak_storm_ms=max(storms),
                                **{f"ref_{k}": float(ref[k]) for k in METRICS[1:]}))
    for arm in dict.fromkeys(r["arm"] for r in results):
        for group in ("coastal", "check", "all"):
            rows = [r for r in results if r["arm"] == arm and
                    (group == "all" or group == r["split"] or (group == "coastal" and r["coastal"]))]
            errors = {k: np.mean([abs(r[k]-r["ref_p95" if k == "p95_ms" else "ref_"+k]) for r in rows])
                      for k in METRICS}
            summary.append(dict(arm=arm, group=group, sites=len(rows), **errors,
                                h12=sum(r["storm_h12"] for r in rows), gale=sum(r["storm_gale"] for r in rows)))
    save("sites.csv", results)
    save("errors.csv", summary)


def region():
    data = np.genfromtxt(DEST / "north.csv", delimiter=",", names=True)
    ref = np.load(ROOT.parent / "1c/era5_monthly.npz")
    rows = []
    for day, season, months in ((5,"MAM",(2,3,4)), (20,"JJA",(5,6,7)),
                                (35,"SON",(8,9,10)), (50,"DJF",(11,0,1))):
        cells = data[data["day"] == day]
        if len(cells) != 48:
            raise ValueError(day)
        land = cells["land"]
        u, v = [interpolate(season_mean(ref[k], ref["month_days"], months),
                            ref["lat"], ref["lon"], cells["lat"], cells["lon"]) for k in ("u10","v10")]
        for zone, ix in (("land", land>=.8), ("mixed", (land>.2)&(land<.8)), ("water", land<=.2),
                         ("Darwin area", (abs(cells["lon"]-130.903)<2.5)&(abs(cells["lat"]+12.479)<2.5))):
            def avg(x):
                return np.average(x[ix], weights=np.cos(np.radians(cells["lat"][ix])))
            for name, a, b in (("ERA5", u, v), ("shared", cells["u"], cells["v"]),
                               ("ERA5 land inputs", cells["land_u"], cells["land_v"])):
                rows.append(dict(season=season, zone=zone, cells=sum(ix), source=name,
                                 mean_vector_speed=avg(np.hypot(a,b)), east=avg(a), north=avg(b),
                                 from_deg=np.degrees(np.arctan2(-avg(a),-avg(b)))%360,
                                 vector_error_ms=avg(np.hypot(a-u,b-v)),
                                 faster_cells=sum((np.hypot(a,b)>np.hypot(u,v)) & ix)))
    save("region.csv", rows)


if __name__ == "__main__":
    if (DEST / "fixed.csv").read_bytes() != (OUT / "bands/27-0.csv").read_bytes():
        raise ValueError("Track export changed")
    if list(read(DEST / "replay.csv")) != [r for r in read(OUT / "bands/cities.csv") if r["arm"] == "27-shared"]:
        raise ValueError("Baseline site export changed")
    sites()
    region()
