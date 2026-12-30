# SPDX-License-Identifier: GPL-3.0-or-later
"""Run from repository root after the isolated sensitivity replay."""
from pathlib import Path
import csv
import json
from collections import defaultdict
import numpy as np

root = Path(".local/atmosphere")
folder = root / "6c2/formation"


def read(path):
    with path.open() as f:
        return list(csv.DictReader(f))


def counts(t):
    return np.histogram(t, np.arange(11)*1440)[0]


def runs(mask):
    edges = np.diff(np.r_[0, mask.astype(int), 0])
    return np.flatnonzero(edges < 0) - np.flatnonzero(edges > 0)


def episodes(events, wind, mm, speed, amount):
    # Allow 12 dry/quiet hours between distinct episodes. An overlap counts once.
    merged = []
    for a, b in sorted((max(0, int(e["begin"])), min(len(mm), int(e["end"]))) for e in events):
        if merged and a - merged[-1][1] < 12:
            merged[-1][1] = max(b, merged[-1][1])
        else:
            merged.append([a, b])
    hits = []
    for a, b in merged:
        wet = np.convolve(mm[a:b], np.ones(min(12, b-a)), "valid").max() >= amount
        windy = np.any(runs(wind[a:b] >= speed) >= 3)
        if wet or windy:
            hits.append(a)
    return counts(hits)


names = {r["tile"]: r["city"] for r in read(root/"6c1/cities_summary.csv") if r["split"] == "calibration"}
sample = {r["tile"] for r in read(root/"6c2/sample.csv")}
lat = np.load(root/"6c1/earth_era5.npz")["lat_deg"]
cross = defaultdict(list)
for r in read(folder/"crossings.csv") + read(folder/"combined-crossings.csv"):
    cross[r["arm"], r["seed"], r["tile"], r["city"]].append(r)
for arm in ("base", "twice", "four"):
    for label, sites in [("all", sample), ("mid", [i for i in sample if 35 <= abs(lat[int(i)]) <= 60]),
                         ("tropical", [i for i in sample if abs(lat[int(i)]) <= 15])]:
        series = [[float(r["at"]) for r in cross[arm,"0",i,"0"]] for i in sites]
        yearly = np.array([counts(t) for t in series])
        print(arm, label, len(sites), "avg, % zero, % <=2, % sites avg <=2, pooled median gap h",
              yearly.mean(), 100*np.mean(yearly==0), 100*np.mean(yearly<=2),
              100*np.mean(yearly.mean(1)<=2), np.median(np.concatenate([np.diff(t) for t in series])))

def blocks():
    for prefix in ("", "combined-"):
        data = np.memmap(folder/(prefix+"hourly.bin"), "<f8", mode="r").reshape(-1,14400,5)
        yield from zip(read(folder/(prefix+"keys.csv")), data, strict=True)



previous = np.loadtxt(root/"6c2/cities.csv", delimiter=",", skiprows=1)
records = []
for key, x in blocks():
    arm, seed, tile = key.values()
    events = cross[arm,seed,tile,"1"]
    region, steady, wind, mm, pressure = x.T
    if arm == "base" and seed == "0":
        ref = previous[previous[:,0] == int(tile)]
        np.testing.assert_allclose(region, ref[:,5], rtol=0, atol=1e-10)
    at = np.array([float(e["at"]) for e in events])
    moderate = episodes(events, wind, mm, 5, 5)
    strong = episodes(events, wind, mm, 8, 10)
    effect = abs(region-steady)
    records.append(dict(arm=arm,seed=seed,city=names[tile],passes=len(at)/10,
        fronts=sum(int(e["front"]) for e in events)/10,zero_pct=100*np.mean(counts(at)==0),
        few_pct=100*np.mean(counts(at)<=2),moderate=moderate.mean(),strong=strong.mean(),
        few_strong_pct=100*np.mean(strong<=2),impact_pct=100*np.mean(effect>=1),
        duration=np.median(runs(effect>=1)),wind=wind.mean(),calm=100*np.mean(wind<3),
        strong_wind=100*np.mean(wind>=5),p95=np.percentile(wind,95),p99=np.percentile(wind,99),
        swing=np.median(abs(wind[24:]-wind[:-24])),wet=100*np.mean(mm>=.1),
        heavy=100*np.mean(mm>=3),annual=mm.sum()/10,pressure12=np.median(abs(pressure[12:]-pressure[:-12])),
        only_wind=episodes(events, wind, mm, 5, np.inf).mean(),
        only_wet=episodes(events, wind, mm, np.inf, 5).mean()))
with (folder/"results.csv").open("w") as f:
    writer = csv.DictWriter(f, fieldnames=list(records[0]))
    writer.writeheader()
    writer.writerows(records)


def show(label, group, cols):
    print(label, *(round(np.mean([r[k] for r in group]),3) for k in cols))


cols = list(records[0])[3:]
print(*cols)
for arm in dict.fromkeys(r["arm"] for r in records):
    show(arm, [r for r in records if r["arm"]==arm], cols)
print(*cols[:8])
for name in names.values():
    show(name, [r for r in records if r["arm"]=="base" and r["city"]==name], cols[:8])
p = json.loads((root/"6c1/cities/cold_cyclone_pressure.json").read_text())["New York"]
snow = json.loads((root/"4f/snow/era5_snow.json").read_text())[-1]
assert all(p[k] == snow[k] for k in ("latitude","longitude","utc_offset_seconds"))
assert p["hourly"]["time"] == snow["hourly"]["time"]
time = np.array(p["hourly"]["time"], dtype="datetime64[h]")
for first in ["2016-01-22","2018-01-03","2018-03-01"]:
    delta = time - np.datetime64(first)
    m = (delta >= np.timedelta64(0,"h")) & (delta < np.timedelta64(72,"h"))
    print(first, np.min(np.array(p["hourly"]["pressure_msl"])[m]),
          *(np.array(snow["hourly"][k])[m].sum() for k in ["precipitation","rain","snowfall"]))

for arm in ("base","twice","four","twiceDepth","twiceSlow"):
    group = [r for r in records if r["arm"] == arm]
    for seed in ("0","1","2"):
        show((arm,seed), [r for r in group if r["seed"]==seed], ["wind","duration","swing"])
era = json.loads((root/"6c1/cities_era5.json").read_text())
obs = np.array([era[n]["hourly"]["wind_speed_10m"] for n in names.values()])
print("ERA mean, calm, strong, mean p95, mean p99, swing", obs.mean(), 100*np.mean(obs<3),
      100*np.mean(obs>=5), *np.percentile(obs,[95,99],axis=1).mean(1),
      np.median(abs(obs[:,24:]-obs[:,:-24]),axis=1).mean())
