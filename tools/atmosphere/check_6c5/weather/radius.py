# SPDX-License-Identifier: GPL-3.0-or-later
"""Measure wind duration on fixed tracks and isolate Darwin's seasonal response."""
import csv
import json
from collections import defaultdict
from datetime import datetime
from math import atan2, cos, degrees, hypot, radians, sin

import numpy as np

from .exposure import OUT, ROOT, SOURCE, YEAR, p95, read

DEST = OUT / "radius"
KT = .514444
OBS = 87648


def save(name, rows):
    with (DEST / name).open("w") as f:
        writer = csv.DictWriter(f, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        for row in rows:
            writer.writerow({k: round(float(v), 3) if isinstance(v, (float, np.floating)) else v
                             for k, v in row.items()})


def archive():
    paths = defaultdict(list)
    with next((ROOT.parent / "reference/ibtracs").glob("*.csv")).open() as f:
        reader = csv.reader(f)
        next(reader)
        next(reader)
        for r in reader:
            if not "2009" <= r[6][:4] <= "2020" or r[13].strip() != "main":
                continue
            if r[6][11:] not in ("00:00:00", "06:00:00", "12:00:00", "18:00:00"):
                continue
            if r[7].strip() != "TS" and r[0] not in paths:
                continue
            h = (datetime.fromisoformat(r[6]) - datetime(2010, 1, 1)).total_seconds() / 3600
            speed = float(r[23].strip() or "nan") * KT
            radii = [float(x.strip() or "nan") * 1.852 for x in r[26:34]]
            paths[r[0]].append((int(h), float(r[8]), float(r[9]), speed, radii))
    return paths


def historical(paths, lat, lon):
    fixes, hours = [], []
    y = radians(lat)
    for sid, path in paths.items():
        for i, a in enumerate(path):
            if abs(a[1] - lat) > 20 or abs(a[2] - lon) > 30:
                continue
            b = path[i+1] if i+1 < len(path) and path[i+1][0] == a[0]+6 else a
            for j in range(6 if a is not b else 1):
                h = a[0]+j
                if not 0 <= h < OBS:
                    continue
                f = j/6
                p = radians(a[1]+f*(b[1]-a[1]))
                d = radians(lon-a[2]-f*(b[2]-a[2]))
                east = sin(d)*cos(y)
                north = cos(p)*sin(y)-sin(p)*cos(y)*cos(d)
                km = 6371*atan2(hypot(east, north), sin(p)*sin(y)+cos(p)*cos(y)*cos(d))
                if km > 1000:
                    continue
                if j == 0:
                    fixes.append((a[3], np.mean(a[4][:4]), np.mean(a[4][4:])))
                q = int((degrees(atan2(east, north)) % 360)//90)
                reach = []
                for k, threshold in enumerate((34, 50)):
                    def facing(point):
                        return 0 if point[3] < threshold*KT else point[4][4*k+q]
                    reach.append(facing(a) if not j else (1-f)*facing(a)+f*facing(b))
                hours.append((sid, h, km, *reach))
    return np.array(fixes), hours


def widths(city, source, fixes):
    for col, kt in enumerate((34, 50), 1):
        bounds = [kt*KT, 26, 33, 43, 55, np.inf]
        for lo, hi in zip(bounds, bounds[1:]):
            sample = fixes[(fixes[:, 0] >= lo) & (fixes[:, 0] < hi), col]
            known = sample[np.isfinite(sample)]
            yield dict(city=city, source=source, kt=kt, min_ms=lo, below_ms=hi,
                       fixes=len(sample), complete=len(known), zeros=sum(known == 0),
                       median_km=np.median(known) if len(known) else None,
                       p95_km=p95(known))


def duration(city, source, label, ids, hours, km, values, hit, n):
    counts = defaultdict(list)
    for sid, h in zip(ids[hit], hours[hit]):
        counts[sid].append(h)
    lengths = [len(v) for v in counts.values()]
    runs = [len(run) for v in counts.values() for run in np.split(v, np.where(np.diff(v)>1)[0]+1)]
    unique = len(set(hours[hit]))
    return dict(city=city, source=source, measure=label, storms=len(lengths), storm_hours=sum(lengths),
                unique_hours=unique, time_pct=100*unique/n, median_per_storm=np.median(lengths) if lengths else None,
                runs=len(runs), median_run=np.median(runs) if runs else None, longest_run=max(runs, default=0),
                unknown_within500=sum((km <= 500) & ~np.isfinite(values)),
                unknown_within1000=sum((km <= 1000) & ~np.isfinite(values)))


def storm_reports():
    paths = archive()
    sizes, durations, events, distance = [], [], [], []
    for site in read(SOURCE / "cities_summary.csv"):
        city, tile = site["city"], site["tile"]
        if city not in ("Numazu", "Miami"):
            continue
        obs, history = historical(paths, float(site["tile_lat"]), float(site["tile_lon"]))
        fixes = np.genfromtxt(DEST / f"{tile}-fixes.csv", delimiter=",", skip_header=1, usecols=(3,5,6))
        sizes.extend(widths(city, "model", fixes))
        sizes.extend(widths(city, "IBTrACS", obs))
        rows = list(read(DEST / f"{tile}-hours.csv"))
        ids = np.array([r["id"] for r in rows])
        h, km, wind, core, r5, r12, r34, r50 = np.array([[float(r[k]) for k in
            ("hour","km","wind","core","r5","r12","r34","r50")] for r in rows]).T
        h = h.astype(int)
        maximum = np.zeros(10*YEAR)
        np.maximum.at(maximum, h, wind)
        previous = list(read(OUT / f"exposure/{tile}.csv"))
        np.testing.assert_allclose(maximum, [float(r["storm"]) for r in previous])
        cloud = np.array([float(r["under_cloud"]) for r in previous])
        # Attribute the upper tail to distance without changing storm cloud or track.
        for limit in (np.inf, 1000, 500, 250, 0):
            keep = km <= limit
            retained = np.zeros_like(maximum)
            np.maximum.at(retained, h[keep], wind[keep])
            distance.append(dict(city=city, within_km=limit, h5=sum(retained>=5),
                                 h12=sum(retained>=12), gale_hours=sum(retained>=17.5),
                                 final_p95_ms=p95(np.maximum(cloud, retained))))
        for speed in (5, 12, 17.5, 50*KT):
            durations.append(duration(city, "model", f"{speed:g} m/s", ids, h, km, wind, wind>=speed, len(maximum)))
        for sid in np.unique(ids[wind >= 12]):
            ix = ids == sid
            gale = ix & (wind >= 17.5)
            events.append(dict(city=city, storm=sid, closest_km=min(km[ix]), peak_ms=max(wind[ix]),
                               core_hours=sum(ix & (km < core)), h5=sum(ix & (wind >= 5)),
                               h12=sum(ix & (wind >= 12)), gale_hours=sum(gale),
                               median_r34_during_gale=np.median(r34[gale]) if gale.any() else None,
                               max_r5_km=max(r5[ix]), max_r12_km=max(r12[ix])))
        sids = np.array([row[0] for row in history])
        t, d, a, b = np.array([row[1:] for row in history]).T
        for label, sim, ref in (("R34", r34, a), ("R50", r50, b)):
            durations.append(duration(city, "model", label, ids, h, km, sim, (km<=1000)&(km<sim), len(maximum)))
            durations.append(duration(city, "IBTrACS", label, sids, t, d, ref, d<ref, OBS))
            complete = ~np.isin(sids, sids[~np.isfinite(ref)])
            durations.append(duration(city, "complete tracks", label, sids[complete], t[complete],
                                      d[complete], ref[complete], d[complete]<ref[complete], OBS))
    save("distance.csv", distance)
    save("widths.csv", sizes)
    save("duration.csv", durations)
    save("events.csv", events)


def darwin():
    ref = json.loads((SOURCE / "cities/darwin.json").read_text())["hourly"]
    era = np.array(ref["wind_speed_10m"])
    direction = np.radians(ref["wind_direction_10m"])
    month = np.array(ref["time"], dtype="datetime64[M]").astype(int)%12
    base = np.genfromtxt(OUT / "exposure/572593.csv", names=True, delimiter=",")
    trial = np.genfromtxt(DEST / "darwin.csv", names=True, delimiter=",")
    np.testing.assert_allclose(base["final"], trial["base"])
    season = ((trial["hour"]/24+2.5)%60)//15
    results = []
    for i, label in enumerate(("MAM", "JJA", "SON", "DJF", "annual")):
        ix = (season == i) | (i == 4)
        obs = (((month-2)%12)//3 == i) | (i == 4)
        u = np.mean(-era[obs]*np.sin(direction[obs]))
        v = np.mean(-era[obs]*np.cos(direction[obs]))
        for name, x in [("ERA5", era[obs]), ("seasonal", base["seasonal"][ix]),
                        ("everyday", base["everyday"][ix]),
                        *((key, trial[key][ix]) for key in ("base","reduce25","reduce50","reduce75"))]:
            results.append(dict(season=label, layer=name, mean_ms=x.mean(), p95_ms=p95(x),
                                below3_pct=100*np.mean(x<3), at_least5_pct=100*np.mean(x>=5),
                                era_vector_ms=hypot(u,v), era_from_deg=degrees(atan2(-u,-v))%360,
                                skipped_calm=sum(ix & (trial["share"]>0) & (trial["calm"]>0))))
    save("darwin-seasons.csv", results)


if __name__ == "__main__":
    storm_reports()
    darwin()
