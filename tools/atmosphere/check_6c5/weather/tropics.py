# SPDX-License-Identifier: GPL-3.0-or-later
"""Check tropical everyday wind changes against seasonal vectors and hourly Darwin winds."""
import json

import numpy as np

from ...run_1c import interpolate, season_mean
from .exposure import OUT, ROOT, SOURCE, YEAR, p95, read
from .taper import save, trial

DEST = OUT / "tropics"
SEASONS = ("MAM", "JJA", "SON", "DJF")
ARMS = ("baseline", "level50", "level0", "belt80", "belt60", "advance2", "advance4")
COASTS = ("west", "central", "east", "southern")


def darwin(dest=DEST, arms=ARMS):
    if (dest / "fixed.csv").read_bytes() != (OUT / "bands/27-0.csv").read_bytes():
        raise ValueError("Storm catalogue mismatch")
    prior = [r for r in read(OUT / "taper/replay.csv") if r["tile"] == "572593"]
    if list(read(dest / "replay.csv")) != prior:
        raise ValueError("Darwin replay mismatch")
    data = np.genfromtxt(dest / "darwin.csv", delimiter=",", names=True)
    np.testing.assert_array_equal(data["hour"], np.arange(10*YEAR))
    cloud = np.loadtxt(OUT / "taper/572593.csv", delimiter=",", skiprows=1, usecols=5)
    np.testing.assert_array_equal(data["baseline"], cloud)
    _, (_, fixed, storm) = trial("572593", validate=True)
    np.testing.assert_allclose(np.maximum(cloud, storm), fixed, atol=.0001)
    era = json.loads((SOURCE / "cities/darwin.json").read_text())["hourly"]
    months = np.array(era["time"], dtype="datetime64[M]").astype(int)%12
    season = ((data["hour"]/24+2.5)%60)//15
    rows = []
    for i, label in enumerate(SEASONS):
        ix = season == i
        ref = np.array(era["wind_speed_10m"])[((months-2)%12)//3 == i]
        for arm in arms:
            if i in (0, 3):
                np.testing.assert_array_equal(data[arm][ix], cloud[ix])
            x = np.maximum(data[arm][ix], storm[ix])
            rows.append(dict(season=label, arm=arm, mean_ms=x.mean(), ref_mean=ref.mean(),
                             p95_ms=p95(x), ref_p95=p95(ref), below3_pct=100*np.mean(x<3),
                             ref_below3=100*np.mean(ref<3), calm_kept=int(data["calm"][ix].sum())))
    save("darwin.csv", rows, dest / "scores")
    return rows


def fields(dest=DEST, arms=ARMS):
    data = np.genfromtxt(dest / "fields.csv", names=True, delimiter=",", dtype=None, encoding="utf8")
    prior = np.genfromtxt(OUT / "taper/north.csv", names=True, delimiter=",")
    ref = np.load(ROOT.parent / "1c/era5_monthly.npz")
    rows, diagnosis, blends = [], [], []
    for i, months in enumerate(((2,3,4), (5,6,7), (8,9,10), (11,0,1))):
        day = 5 + 15*i
        sample = data[data["day"] == day]
        base = sample[sample["arm"] == "baseline"]
        lat, lon, land = base["lat"], base["lon"], base["land"]
        mixed = (land>.2)&(land<.8)
        north = (lat < -10)&(lon>120)&(lon<150)
        for k in ("lat","lon","land","u","v"):
            np.testing.assert_array_equal(base[k][north], prior[prior["day"] == day][k])
        zones = {"north": north, "Darwin": (abs(lon-130.903)<2.5)&(abs(lat+12.479)<2.5),
                 "west": mixed&(lon>100)&(lon<120), "central": mixed&(lon>120)&(lon<150),
                 "east": mixed&(lon>150)&(lon<165), "southern": mixed}
        u, v = [interpolate(season_mean(ref[k], ref["month_days"], months),
                            ref["lat"], ref["lon"], lat, lon) for k in ("u10", "v10")]
        original = np.hypot(base["u"]-u, base["v"]-v)
        for arm in arms:
            part = sample[sample["arm"] == arm]
            for k in (("lat","lon","land","u","v") if i in (0,3) else ("lat","lon","land")):
                np.testing.assert_array_equal(part[k], base[k])
            error = np.hypot(part["u"]-u, part["v"]-v)
            for zone, ix in zones.items():
                def avg(x):
                    return np.average(x[ix], weights=np.cos(np.radians(lat[ix])))
                loss = error-original
                worst = np.argmax(np.where(ix, loss, -np.inf))
                rows.append(dict(season=SEASONS[i], arm=arm, zone=zone, cells=sum(ix),
                                 error_ms=avg(error), delta_ms=avg(loss), north_ms=avg(part["v"]),
                                 ref_north=avg(v), east_ms=avg(part["u"]), ref_east=avg(u),
                                 worse=sum(ix & (loss>1e-9)), over025=sum(ix & (loss>.25)),
                                 max_loss=max(0,loss[worst]), worst_lat=lat[worst] if loss[worst]>0 else None,
                                 worst_lon=lon[worst] if loss[worst]>0 else None))
            # Post-selection sensitivity only. Neither a new solve nor a local replay.
            if arm == "belt80" and i in (1,2):
                nearby = zones["west"] | zones["central"] | zones["east"]
                for j in np.flatnonzero(nearby & (loss>.25)):
                    diagnosis.append(dict(season=SEASONS[i], lat=lat[j], lon=lon[j], loss=loss[j],
                                          ref_east=u[j], base_east=base["u"][j], trial_east=part["u"][j],
                                          ref_north=v[j], base_north=base["v"][j], trial_north=part["v"][j]))
                for fraction in (.25, .4, .5, 1.):
                    du = base["u"] + fraction*(part["u"]-base["u"])-u
                    dv = base["v"] + fraction*(part["v"]-base["v"])-v
                    diff = np.hypot(du,dv)-original
                    def delta(mask):
                        return np.average(diff[mask], weights=np.cos(np.radians(lat[mask])))
                    blends.append(dict(season=SEASONS[i], fraction=fraction, north_delta=delta(north),
                                       nearby_max_loss=max(diff[nearby]), coast_max_loss=max(diff[mixed]),
                                       **{zone: delta(zones[zone]) for zone in COASTS}))
    save("components.csv", diagnosis, dest / "scores")
    save("sensitivity.csv", blends, dest / "scores")
    save("vectors.csv", rows, dest / "scores")
    return rows


def select(local, region, dest=DEST, arms=ARMS, veto=COASTS[:3]):
    """Zones in veto fail on any single cell losing more than 0.25 m/s."""
    scores = []
    for arm in arms[1:]:
        errors, failures = [], []
        for s in ("JJA", "SON"):
            subset = {r["zone"]: r for r in region if r["arm"] == arm and r["season"] == s}
            city = {r["arm"]: r for r in local if r["season"] == s}
            errors.append(subset["north"]["error_ms"])
            if subset["north"]["delta_ms"] >= 0:
                failures.append(f"{s} north")
            for metric in ("mean", "p95"):
                target = city[arm]["ref_"+metric]
                key = metric+"_ms"
                if abs(city[arm][key]-target) >= abs(city["baseline"][key]-target):
                    failures.append(f"{s} Darwin {metric}")
            for zone in COASTS:
                if subset[zone]["delta_ms"] > 0:
                    failures.append(f"{s} {zone}")
                if zone in veto and subset[zone]["over025"]:
                    failures.append(f"{s} {zone} cell")
        scores.append(dict(arm=arm, regional_error=np.mean(errors), passed=not failures,
                           misses=" | ".join(failures)))
    save("selection.csv", scores, dest / "scores")
    return scores


def main():
    (DEST / "scores").mkdir(exist_ok=True)
    select(darwin(), fields())


if __name__ == "__main__":
    main()
